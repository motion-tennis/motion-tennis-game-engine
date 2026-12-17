using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MotionTennis.PhysicsUdp
{
    public sealed class PhysicsPeerFrame
    {
        private readonly PhysicsSample[] slots;
        public readonly ulong Session,CapturedUs,LastPacketUs,StatusReceivedUs;
        public readonly PhysicsStatus Status;
        public readonly long Received,Results,Invalid,Duplicates,Overloaded,Expired,SendErrors;
        public readonly string LastWarning;
        internal PhysicsPeerFrame(ulong session,ulong now,ulong last,PhysicsStatus status,ulong statusAt,PhysicsSample[] samples,
            long received,long results,long invalid,long duplicates,long overloaded,long expired,long sendErrors,string warning)
        { Session=session;CapturedUs=now;LastPacketUs=last;Status=status;StatusReceivedUs=statusAt;slots=samples;
            Received=received;Results=results;Invalid=invalid;Duplicates=duplicates;Overloaded=overloaded;Expired=expired;SendErrors=sendErrors;LastWarning=warning; }
        public PhysicsSample ForSlot(int i) => slots[i];
        public bool SlotFresh(int i,ulong maximumAgeUs=1000000) => slots[i].Input!=null&&CapturedUs>=slots[i].ReceivedUs&&
            CapturedUs-slots[i].ReceivedUs<=maximumAgeUs;
        public bool StatusFresh => Status!=null&&CapturedUs>=StatusReceivedUs&&CapturedUs-StatusReceivedUs<=1000000;
    }
    // Networking never calls Unity. Typed results use the main-frame pump; raw ACKs do not.
    // A stalled Editor expires queued work technically; it does not close the socket or clear poses.
    public sealed class PhysicsUdpEndpoint : IDisposable
    {
        private sealed class Pending
        {
            internal PhysicsInput Input;
            internal ulong ReceivedUs;
        }
        private readonly struct PendingResult
        {
            internal readonly byte[] Bytes;
            internal readonly PhysicsIdentity Identity;
            internal readonly PhysicsDisposition Disposition;
            internal readonly PhysicsServeDisposition Serve;
            internal readonly ulong Frame,Sequence;
            internal readonly uint Gesture;
            internal PendingResult(byte[] bytes,PhysicsInput input,PhysicsDisposition disposition,PhysicsServeDisposition serve,ulong frame,ulong seq)
            { Bytes=bytes;Identity=input.Identity;Disposition=disposition;Serve=serve;Frame=frame;Sequence=seq;Gesture=input.Gesture; }
            internal string Describe() => "motion.v04 Envelope.input_result: controller="+Identity.Controller+", boot="+Identity.Boot+
                ", request="+Identity.Request+", sample="+Identity.Sample+", run="+Identity.Run+", pi="+Identity.PiSession+
                ", slot="+Identity.Slot+", association="+Identity.Association+", calibration="+Identity.Calibration+
                ", disposition="+(uint)Disposition+" ("+Disposition+"), unity_tick="+Frame+", message_seq="+Sequence+
                ", gesture="+Gesture+", serve="+(uint)Serve+", contact_id=0, contact_tick=0, feedback_eligible=false";
        }
        private readonly object gate=new object();
        private readonly Queue<Pending> pending=new Queue<Pending>();
        private readonly Queue<PendingResult> outgoing=new Queue<PendingResult>();
        private readonly PhysicsSample[] latest=new PhysicsSample[4];
        private readonly PhysicsIdentity[] lastSeen=new PhysicsIdentity[4];
        private readonly HashSet<string>[] retiredBindings={new HashSet<string>(),new HashSet<string>(),new HashSet<string>(),new HashSet<string>()};
        private readonly Queue<string>[] retiredBindingOrder={new Queue<string>(),new Queue<string>(),new Queue<string>(),new Queue<string>()};
        private readonly HashSet<ulong> retiredSessions=new HashSet<ulong>();
        private readonly Queue<ulong> retiredOrder=new Queue<ulong>();
        private readonly IPAddress peerAddress;
        private readonly IPEndPoint destination;
        private readonly string bindAddress;
        private readonly int port;
        private readonly bool rawDiagnostics;
        private static readonly byte[] helloBytes=Encoding.UTF8.GetBytes(RawUdpDiagnostics.Greeting);
        private static readonly byte[] ackBytes=Encoding.UTF8.GetBytes(RawUdpDiagnostics.Acknowledgement);
        private int helloPending;
        private long rawReceived,rawAcksSent,rawHellosSent,rawAcksReceived;
        private ulong lastRawReceivedUs;
        private int lastRawBytes;
        private string lastRawPeer="",lastSentPeer="";
        private byte[] lastRxPayload,lastTxPayload;
        private PacketDecision lastRxDecision;
        private PendingResult? lastSentResult;
        private byte[] lastAckPayload;
        private string lastAckPeer="";
        private PendingResult? lastAckResult;
        private UdpClient socket;
        private Thread worker;
        private volatile bool stopping;
        private ulong session,sequence,statusSequence,lastPacketUs,statusReceivedUs,currentFrame=1;
        private PhysicsStatus status;
        private long received,results,invalid,duplicates,overloaded,expired,sendErrors;
        private string warning="";
        public const int MaximumPending=256;
        public const ulong ReplyQueueBudgetUs=25000;
        public readonly ulong UnitySession;
        public UdpPacketCapture PacketCapture { get; }=new UdpPacketCapture();
        public bool Running => socket!=null&&!stopping;
        public bool RawDiagnostics => rawDiagnostics;
        // Port zero is supported for isolated user-run loopback tests.
        public int BoundInputPort => socket?.Client.LocalEndPoint is IPEndPoint bound?bound.Port:0;
        public PhysicsUdpEndpoint(string bind="0.0.0.0",int listenPort=41050,string piAddress="127.0.0.1",int piResultPort=41051,bool rawUdpDiagnostics=false)
        {
            if(!IPAddress.TryParse(piAddress,out peerAddress)||peerAddress.AddressFamily!=AddressFamily.InterNetwork)
                throw new ArgumentException("Configure the Pi IPv4 address (127.0.0.1 for the Python mock).");
            if(listenPort<0||listenPort>65535||piResultPort<1||piResultPort>65535)throw new ArgumentOutOfRangeException(nameof(listenPort));
            bindAddress=bind;port=listenPort;destination=new IPEndPoint(peerAddress,piResultPort);rawDiagnostics=rawUdpDiagnostics;
            byte[] random=new byte[7];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(random);
            ulong id=0;foreach(byte b in random)id=(id<<8)|b;UnitySession=id==0?1:id;
        }
        public void Start()
        {
            if(socket!=null)throw new InvalidOperationException("Endpoint already started.");
            UdpClient candidate=null;
            try
            {
                candidate=new UdpClient(AddressFamily.InterNetwork);candidate.Client.ExclusiveAddressUse=true;
                candidate.Client.ReceiveBufferSize=262144;
                candidate.Client.SendTimeout=10;
                candidate.Client.Bind(new IPEndPoint(IPAddress.Parse(bindAddress),port));socket=candidate;stopping=false;
                worker=new Thread(Run){IsBackground=true,Name="Motion Tennis physics UDP"};worker.Start();
            }
            catch { candidate?.Close();socket=null;throw; }
        }
        private void Run()
        {
            while(!stopping)
            {
                try
                {
                    if(Interlocked.Exchange(ref helloPending,0)!=0)
                        SendRaw(helloBytes,destination,"raw_hello_sent");
                    // Bound each receive burst so timers/outgoing replies cannot starve.
                    if(socket.Client.Poll(2000,SelectMode.SelectRead))
                        for(int n=0;n<128&&!stopping;n++)
                        {
                            IPEndPoint from=new IPEndPoint(IPAddress.Any,0);byte[] bytes=socket.Receive(ref from);
                            if(rawDiagnostics)
                            {
                                ReceiveRaw(bytes,from);
                                if(socket.Available==0)break;
                                continue;
                            }
                            PacketDecision decision;
                            if(from.Address.Equals(peerAddress)&&from.Port==destination.Port)decision=Receive(bytes);
                            else
                            {
                                string reason="Expected Pi "+destination+", received from "+from+".";
                                lock(gate) { invalid++;warning=reason; }
                                decision=new PacketDecision("peer_rejected",reason);
                            }
                            RememberReceived(bytes,from,decision);
                            PacketCapture.Record("RX",from,bytes,decision);
                            if(socket.Available==0)break;
                        }
                    lock(gate)
                    {
                        ulong now=PhysicsClock.NowUs;
                        while(pending.Count>0&&now-pending.Peek().ReceivedUs>ReplyQueueBudgetUs)
                        { var item=pending.Dequeue();expired++;warning="Input waited over 25 ms for a Unity frame; technical rejection, visual pose retained.";
                            Reply(item.Input,PhysicsDisposition.TechnicalFailure); }
                    }
                    Flush();
                }
                catch(ObjectDisposedException) { if(stopping)break;RecordSendError("UDP socket disposed.");break; }
                catch(SocketException e)
                {
                    if(stopping)break;
                    RecordSendError("UDP socket: "+e.SocketErrorCode+". Waiting for the configured peer.");
                    // ICMP port-unreachable while the Pi is stopped is recoverable.
                    Thread.Sleep(5);
                }
                catch(Exception e) { if(stopping)break;RecordSendError(e.GetType().Name+": "+e.Message);Thread.Sleep(5); }
            }
        }
        private void RecordSendError(string text) { lock(gate) { sendErrors++;warning=text; } }
        public bool RequestHello()
        {
            if(!Running)return false;
            Interlocked.Exchange(ref helloPending,1);return true;
        }
        private void ReceiveRaw(byte[] bytes,IPEndPoint from)
        {
            bool acknowledgement=RawUdpDiagnostics.IsAcknowledgement(bytes);
            string preview=RawUdpDiagnostics.Preview(bytes);
            var decision=new PacketDecision(acknowledgement?"raw_ack_received":"raw_received",
                acknowledgement?"ACK received; no ACK-of-ACK is sent.":"All peers/formats accepted for diagnostics only; not interpreted as player data.",preview);
            RememberReceived(bytes,from,decision);
            PacketCapture.Record("RX",from,bytes,decision);
            // The Pi has a dedicated receive port independent of its sending socket.
            // Use the configured Pi endpoint, not an observed source port. This is not a game result.
            // Avoid an ACK echo loop when the other endpoint also acknowledges every message.
            if(!acknowledgement)SendRaw(ackBytes,destination,"raw_ack_sent");
        }
        private void SendRaw(byte[] bytes,IPEndPoint target,string outcome)
        {
            try
            {
                socket.Send(bytes,bytes.Length,target);
                RememberSent(bytes,target,null);
                PacketCapture.Record("TX",target,bytes,new PacketDecision(outcome,"Raw UTF-8 diagnostic payload; not Protobuf.",Encoding.UTF8.GetString(bytes)));
            }
            catch(SocketException e)
            {
                RecordSendError("Raw UDP send: "+e.SocketErrorCode);
                PacketCapture.Record("TX",target,bytes,new PacketDecision("raw_send_error",e.SocketErrorCode.ToString()));
            }
        }
        private void RememberReceived(byte[] bytes,IPEndPoint from,PacketDecision decision)
        {
            lock(gate)
            {
                rawReceived++;if(RawUdpDiagnostics.IsAcknowledgement(bytes))rawAcksReceived++;
                lastRawReceivedUs=PhysicsClock.NowUs;lastRawBytes=bytes.Length;lastRawPeer=from.ToString();
                lastRxPayload=bytes;lastRxDecision=decision;
            }
        }
        private void RememberSent(byte[] bytes,IPEndPoint target,PendingResult? reply)
        {
            lock(gate)
            {
                if(reply.HasValue)results++;
                else if(RawUdpDiagnostics.IsAcknowledgement(bytes))rawAcksSent++;else rawHellosSent++;
                lastTxPayload=bytes;lastSentPeer=target.ToString();lastSentResult=reply;
                if(reply.HasValue||RawUdpDiagnostics.IsAcknowledgement(bytes))
                { lastAckPayload=bytes;lastAckPeer=target.ToString();lastAckResult=reply; }
            }
        }
        public RawUdpFrame CaptureRaw()
        {
            RawUdpFrame frame;byte[] rx,tx,ack;PacketDecision decision;PendingResult? reply,ackResult;
            lock(gate)
            {
                frame=new RawUdpFrame{Received=rawReceived,RawAcksSent=rawAcksSent,ProtobufAcksSent=results,HellosSent=rawHellosSent,
                    AcksReceived=rawAcksReceived,LastReceivedUs=lastRawReceivedUs,LastBytes=lastRawBytes,LastPeer=lastRawPeer,
                    LastSentPeer=lastSentPeer,LastSentBytes=lastTxPayload?.Length??0,
                    LastAckPeer=lastAckPeer,LastAckBytes=lastAckPayload?.Length??0};
                rx=lastRxPayload;tx=lastTxPayload;decision=lastRxDecision;reply=lastSentResult;ack=lastAckPayload;ackResult=lastAckResult;
            }
            // Format the display on its consumer thread, outside the networking lock.
            // No full packet history or file capture is needed to keep this view alive.
            frame.LastPreview=rx==null?"Waiting for UDP messages.":RawUdpDiagnostics.Preview(rx);
            frame.LastDecision=decision.Outcome==null?"Waiting":decision.Outcome+": "+decision.Detail;
            if(rx==null)frame.LastDecoded="Waiting for a message.";
            else if(!string.IsNullOrEmpty(decision.Decoded))frame.LastDecoded=decision.Decoded;
            else
            {
                try { frame.LastDecoded=UdpPacketCapture.Describe(PhysicsCodec.Decode(rx)); }
                catch(FormatException e) { frame.LastDecoded="Raw payload / "+e.Message; }
            }
            frame.LastHex=HexPreview(rx);
            frame.LastSentSummary=reply.HasValue?reply.Value.Describe():tx==null?"Waiting for an ACK.":RawUdpDiagnostics.Preview(tx);
            frame.LastSentHex=HexPreview(tx);
            frame.LastAckSummary=ackResult.HasValue?ackResult.Value.Describe():ack==null?"Waiting for a RacketInput to acknowledge.":RawUdpDiagnostics.Preview(ack);
            frame.LastAckHex=HexPreview(ack);return frame;
        }
        private static string HexPreview(byte[] bytes) => bytes==null||bytes.Length==0?"":
            BitConverter.ToString(bytes,0,Math.Min(256,bytes.Length)).Replace("-"," ")+(bytes.Length>256?" ...":"");
        private PacketDecision Receive(byte[] bytes)
        {
            PhysicsEnvelope envelope;
            try { envelope=PhysicsCodec.Decode(bytes); }
            catch(FormatException e)
            {
                lock(gate) { invalid++;warning=e.Message; }
                return new PacketDecision("decode_error",e.Message);
            }
            string decoded=PacketCapture.Active?UdpPacketCapture.Describe(envelope):"";
            ulong now=PhysicsClock.NowUs;
            lock(gate)
            {
                if(retiredSessions.Contains(envelope.Session))
                { duplicates++;return new PacketDecision("retired_session","Packet belongs to a superseded Pi session.",decoded); }
                if(envelope.Input!=null&&envelope.Input.Identity.PiSession!=envelope.Session||
                    envelope.Status!=null&&envelope.Status.PiSession!=envelope.Session)
                {
                    invalid++;warning="Pi body/envelope session mismatch.";
                    return new PacketDecision("session_mismatch",warning,decoded);
                }
                if(session!=envelope.Session)
                {
                    if(session!=0)
                    {
                        retiredSessions.Add(session);retiredOrder.Enqueue(session);
                        if(retiredOrder.Count>16)retiredSessions.Remove(retiredOrder.Dequeue());
                        while(pending.Count>0)Reply(pending.Dequeue().Input,PhysicsDisposition.TechnicalFailure);
                    }
                    session=envelope.Session;Array.Clear(latest,0,4);Array.Clear(lastSeen,0,4);
                    for(int i=0;i<4;i++) { retiredBindings[i].Clear();retiredBindingOrder[i].Clear(); }
                    status=null;statusReceivedUs=statusSequence=0;
                    warning="New Pi session / confirm its reported bindings locally before playing.";
                }
                received++;lastPacketUs=now;
                if(envelope.Status!=null)
                {
                    if(envelope.Sequence<=statusSequence)
                    { duplicates++;return new PacketDecision("old_status","Status sequence did not increase.",decoded); }
                    var ids=new HashSet<uint>();var slots=new HashSet<uint>();
                    foreach(var c in envelope.Status.Controllers)
                        if(c.Controller==0||c.Slot<1||c.Slot>4||!ids.Add(c.Controller)||!slots.Add(c.Slot)||
                            !Float3.IsFinite(c.SamplesPerSecond)||c.SamplesPerSecond<0)
                        {
                            invalid++;warning="Invalid/duplicate controller in PiStatus.";
                            return new PacketDecision("invalid_status",warning,decoded);
                        }
                    status=envelope.Status;statusReceivedUs=now;statusSequence=envelope.Sequence;
                    return new PacketDecision("accepted_status","Status alone does not provide a usable racket pose.",decoded);
                }
                var input=envelope.Input;
                if(!input.Identity.Valid)
                {
                    invalid++;warning=UdpPacketCapture.InputProblem(input);Reply(input,PhysicsDisposition.InvalidInput);
                    return new PacketDecision("invalid_identity",warning,decoded);
                }
                int index=(int)input.Identity.Slot-1;
                var previous=lastSeen[index];string binding=BindingKey(input.Identity);
                if(retiredBindings[index].Contains(binding)||previous.Valid&&previous.SameBinding(input.Identity)&&
                    (input.Identity.Request<=previous.Request||input.Identity.Sample<=previous.Sample))
                {
                    duplicates++;
                    return new PacketDecision("duplicate_or_old_input","Retired binding, or request/sample did not increase.",decoded);
                }
                if(previous.Valid&&!previous.SameBinding(input.Identity))
                {
                    string retired=BindingKey(previous);retiredBindings[index].Add(retired);retiredBindingOrder[index].Enqueue(retired);
                    if(retiredBindingOrder[index].Count>16)retiredBindings[index].Remove(retiredBindingOrder[index].Dequeue());
                }
                lastSeen[index]=input.Identity;
                if(!input.Valid||!input.OrientationValid||input.Quality==3)
                {
                    invalid++;warning=UdpPacketCapture.InputProblem(input);Reply(input,PhysicsDisposition.InvalidInput);
                    return new PacketDecision("invalid_pose_or_quality",warning,decoded);
                }
                // This mailbox is presentation only. Updating it cannot authorize a ball contact.
                latest[index]=new PhysicsSample(input,now);
                if(pending.Count>=MaximumPending)
                {
                    overloaded++;warning="Unity input queue full; technical rejection, socket remains open.";
                    Reply(input,PhysicsDisposition.TechnicalFailure);
                    return new PacketDecision("queue_full",warning,decoded);
                }
                pending.Enqueue(new Pending{Input=input,ReceivedUs=now});
                return new PacketDecision("queued_input","Usable pose retained; queued for no-contact diagnostic frame pump.",decoded);
            }
        }
        private static string BindingKey(PhysicsIdentity id) => id.Run+":"+id.PiSession+":"+id.Controller+":"+id.Boot+":"+id.Association+":"+id.Calibration;
        public void PumpFrame(ulong frame)
        {
            lock(gate)
            {
                currentFrame=Math.Max(1,frame);ulong now=PhysicsClock.NowUs;
                while(pending.Count>0)
                {
                    var item=pending.Dequeue();bool late=now-item.ReceivedUs>ReplyQueueBudgetUs;
                    if(late) { expired++;warning="Delayed Unity frame / input rejected technically; pose retained."; }
                    // Explicit no-ball diagnostic: F/G/K/L remain the isolated preview's contacts.
                    Reply(item.Input,late?PhysicsDisposition.TechnicalFailure:PhysicsDisposition.AppliedNoContact);
                }
            }
        }
        private void Reply(PhysicsInput input,PhysicsDisposition disposition)
        {
            if(outgoing.Count>=512) { overloaded++;warning="Outgoing UDP queue full; reply dropped and counted.";return; }
            var serve=input.Gesture==0?PhysicsServeDisposition.NotSupplied:PhysicsServeDisposition.IrrelevantPhase;
            ulong replySequence=++sequence;
            var bytes=PhysicsCodec.EncodeResult(input.Identity,input.Gesture,UnitySession,replySequence,currentFrame,disposition,serve);
            outgoing.Enqueue(new PendingResult(bytes,input,disposition,serve,currentFrame,replySequence));
        }
        private void Flush()
        {
            for(int n=0;n<512&&!stopping;n++)
            {
                PendingResult reply;lock(gate) { if(outgoing.Count==0)return;reply=outgoing.Dequeue(); }
                byte[] bytes=reply.Bytes;
                try
                {
                    socket.Send(bytes,bytes.Length,destination);RememberSent(bytes,destination,reply);
                    PacketCapture.Record("TX",destination,bytes,new PacketDecision("sent_result",
                        "Protobuf motion.v04 InputResult; no ASCII ACK or physical hit cue.",PacketCapture.Active?reply.Describe():""));
                }
                catch(SocketException e)
                {
                    RecordSendError("UDP send: "+e.SocketErrorCode);
                    PacketCapture.Record("TX",destination,bytes,new PacketDecision("send_error",e.SocketErrorCode.ToString(),
                        PacketCapture.Active?reply.Describe():""));
                }
            }
        }
        public PhysicsPeerFrame Capture()
        {
            lock(gate)return new PhysicsPeerFrame(session,PhysicsClock.NowUs,lastPacketUs,status,statusReceivedUs,(PhysicsSample[])latest.Clone(),
                received,results,invalid,duplicates,overloaded,expired,sendErrors,warning);
        }
        public void Dispose()
        {
            stopping=true;var owned=socket;owned?.Close();
            if(worker!=null&&Thread.CurrentThread!=worker)worker.Join(500);
            worker=null;socket=null;
        }
    }
}
