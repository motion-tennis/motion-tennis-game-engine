using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using static MotionTennis.Protocol.V04.ProtocolContract;

namespace MotionTennis.Protocol.V04
{
    public interface IRacketInputEvaluator
    {
        // Called once for each fresh admitted input by ONE chosen evaluation owner.
        // Real Unity physics must stay on Unity's simulation thread. The no-ball fixture
        // uses a separate managed-only evaluator, never a MonoBehaviour, on its worker.
        // The returned result must echo the input; transport never declares a hit.
        WireMessage Evaluate(WireMessage input,ulong tick,ulong evaluatedPiUs,ulong mappingId);
    }
    public sealed class PiUnityServer : IDisposable
    {
        private sealed class Batch
        { internal WireMessage Input,Result; internal byte[] Bytes; internal ulong Received,Finished; internal bool AgeWarned,Replay; }
        private sealed class PendingCommand
        { internal WireMessage Body; internal string Name; internal ulong Started,LastSend; }
        private readonly object sync=new object();
        private readonly byte[] session=Guid.NewGuid().ToByteArray(),game=Guid.NewGuid().ToByteArray(),run;
        private readonly List<FramedConnection> connections=new List<FramedConnection>();
        private readonly Queue<Batch> waiting=new Queue<Batch>();
        private readonly Dictionary<ulong,Batch> batches=new Dictionary<ulong,Batch>();
        private readonly Dictionary<string,ulong> inputSequences=new Dictionary<string,ulong>();
        private readonly UnityClockMapping mapping=new UnityClockMapping();
        private TcpListener controlListener,dataListener;
        private string bindingStage="Listener not started.";
        public string BindingStage { get { lock(sync)return bindingStage; } }
        private FramedConnection control,data;
        private byte[] piSession;
        private ulong piNode,piClock,controlRxSeq,dataRxSeq,controlTxSeq,dataTxSeq,lastControl,lastStatus,lastHeartbeat,heartbeatSeq,commandId,tick,batchHigh,rosterRevision;
        private PendingCommand pending;
        private WireMessage roster,proposedRoster,status;
        private bool running,suspended=true;
        private string detail="Stopped.";
        private string firstFailure="";
        private string lastDisconnect="";
        private ulong disconnectCount;
        private ulong receivedBatches,sentResults,errors,droppedHeartbeats;
        private ulong lastEvaluationUs,maxEvaluationGapUs,maxIngressAgeUs;
        private ulong timingWarnings;
        private string lastTimingWarning="";
        private ulong readinessInvalidSince;
        private readonly WireMessage[] lastInputs=new WireMessage[4];
        private readonly ulong[] lastInputTimes=new ulong[4];
        private readonly ulong[] lastDispositions=new ulong[4];
        public readonly int ControlPort,DataPort;
        public readonly bool TimingWarningsOnly;
        public bool Running { get { lock(sync)return running; } }
        public string Summary { get { lock(sync)return detail; } }
        public string FirstFailure { get { lock(sync)return firstFailure; } }
        public string LastDisconnect { get { lock(sync)return lastDisconnect; } }
        public ulong DisconnectCount { get { lock(sync)return disconnectCount; } }
        public ulong TimingWarningCount { get { lock(sync)return timingWarnings; } }
        public string LastTimingWarning { get { lock(sync)return lastTimingWarning; } }
        public bool Ready { get { lock(sync)return CanResume(NativeClock.NowUs); } }
        public bool Suspended { get { lock(sync)return suspended; } }
        public bool HasInstalledRoster { get { lock(sync)return roster!=null; } }
        public bool CommandPending { get { lock(sync)return pending!=null; } }
        public string ResumeBlockReason
        {
            get { lock(sync)return pending!=null?"Waiting for command "+pending.Body.U("command_id")+" acknowledgement.":CheckResume(NativeClock.NowUs); }
        }
        public string Diagnostics
        {
            get
            {
                lock(sync)
                {
                    string reason=pending!=null?"waiting for command "+pending.Body.U("command_id"):CheckResume(NativeClock.NowUs);
                    if(reason.Length==0)reason=suspended?"READY; click Resume MOCK exchange":"RUNNING";
                    return "PI MOCK / "+detail+"\n"+LinkSummary+"\n"+DeviceSummary+"\nResume: "+reason+
                        "\nFirst failure="+(firstFailure.Length==0?"none":firstFailure)+
                        "\nRecoverable disconnects="+disconnectCount+", last="+lastDisconnect+
                        "\nTiming policy="+(TimingWarningsOnly?"MOCK WARNINGS ONLY (diagnostic profile deviation)":"strict")+
                        ", warnings="+timingWarnings+", last="+lastTimingWarning+
                        "\nIngress queued="+waiting.Count+", outgoing data="+(data?.Queued??0)+
                        "\nEvaluation max gap="+maxEvaluationGapUs+" us, max ingress age="+maxIngressAgeUs+" us"+
                        "\nRX batches="+receivedBatches+", queued results="+sentResults+", protocol errors="+errors+"\nRun="+RunId+"\nGame="+GameId;
                }
            }
        }
        public ulong ReceivedBatches { get { lock(sync)return receivedBatches; } }
        public ulong SentResults { get { lock(sync)return sentResults; } }
        public ulong Errors { get { lock(sync)return errors; } }
        public ulong EvaluationTicks { get { lock(sync)return tick; } }
        public string GameId => new Guid(game).ToString();
        public string RunId => new Guid(run).ToString();
        public string LinkSummary { get { lock(sync)return "control="+(control?.Attached==true)+", data="+(data?.Attached==true)+", roster="+(roster?.U("roster_revision")??0)+", clock="+(mapping.Value?.U("mapping_id")??0)+", tick="+tick; } }
        public string DeviceSummary
        {
            get { lock(sync)return status==null?"Devices: waiting for Pi status":"MOCK controllers: "+string.Join(", ",status.Messages("controllers").Select(c=>c.U("controller_id")+" state="+c.U("link_state")))+
                " / camera state="+status.M("camera").U("state")+", frame="+status.M("camera").U("frame_id"); }
        }
        public WireMessage LatestInput(int slot) { lock(sync)return lastInputs[slot]; }
        public ulong LastDisposition(int slot) { lock(sync)return lastDispositions[slot]; }
        public PiLobbyFrame CaptureLobbyFrame()
        {
            lock(sync)
            {
                ulong now=NativeClock.NowUs;
                bool clock=mapping.TryMap(now,out var piNow,out var uncertainty);
                bool fresh=status!=null&&now>=lastStatus&&now-lastStatus<=1000000;
                var controllers=new List<PiControllerInfo>();var persons=new List<uint>();var installed=new List<PiRosterBinding>();
                if(status!=null)foreach(var c in status.Messages("controllers"))
                    controllers.Add(new PiControllerInfo(c,fresh&&clock&&Fresh(piNow,c.U("last_seen_pi_us"),1000000,uncertainty)));
                var camera=status?.M("camera");
                if(camera!=null)foreach(var p in camera.Items("person_ids"))persons.Add(Convert.ToUInt32(p));
                if(roster!=null)foreach(var b in roster.Messages("players"))installed.Add(PiRosterBinding.FromWire(b));
                Guid tracker=camera!=null&&camera.B("tracking_session_id").Length==16?new Guid(camera.B("tracking_session_id")):Guid.Empty;
                return new PiLobbyFrame(piSession==null?Guid.Empty:new Guid(piSession),new Guid(game),tracker,
                    control?.Attached==true&&data?.Attached==true,fresh,clock,fresh&&clock&&camera!=null&&camera.U("state")==3&&camera.Flag("timing_valid")&&Fresh(piNow,camera.U("last_frame_received_pi_us"),1000000,uncertainty),
                    pending!=null,suspended,running&&!suspended&&CanResume(now),(uint)(roster?.U("roster_revision")??0),CheckResume(now),detail,controllers,persons,installed,CanContinuePreview(now));
            }
        }
        // All four slots share one source/roster fence and one read, independent of cameras.
        public RacketVisualFrame CaptureRacketVisualFrame()
        {
            lock(sync)
            {
                ulong now=NativeClock.NowUs;var values=new RacketVisualSample[4];
                for(int i=0;i<4;i++)
                {
                    bool right=true;
                    if(roster!=null)foreach(var binding in roster.Messages("players"))
                        if(binding.U("player_slot")== (ulong)i+1) { right=binding.U("hand")==1;break; }
                    values[i]=new RacketVisualSample(lastInputs[i],right,lastInputTimes[i],lastDispositions[i]);
                }
                return new RacketVisualFrame(piSession==null?Guid.Empty:new Guid(piSession),roster?.U("roster_revision")??0,now,
                    CanContinuePreview(now),values);
            }
        }
        private void ClearRacketVisuals()
        {
            Array.Clear(lastInputs,0,4);Array.Clear(lastInputTimes,0,4);Array.Clear(lastDispositions,0,4);
            readinessInvalidSince=0;
        }
        public PiUnityServer(byte[] runId,int controlPort=41041,int dataPort=41010,bool timingWarningsOnly=false)
        { if(runId.Length!=16)throw new ArgumentException("Run ID must be 16 bytes."); run=(byte[])runId.Clone(); ControlPort=controlPort; DataPort=dataPort; TimingWarningsOnly=timingWarningsOnly; }
        public void Start(string bindAddress="127.0.0.1")
        {
            lock(sync)
            {
                if(running)return;
                try
                {
                    controlListener=new TcpListener(IPAddress.Parse(bindAddress),ControlPort); dataListener=new TcpListener(IPAddress.Parse(bindAddress),DataPort);
                    bindingStage="control TCP "+bindAddress+":"+ControlPort;controlListener.Start(2);
                    bindingStage="data TCP "+bindAddress+":"+DataPort;dataListener.Start(2);
                    running=true; detail="Listening / PI MOCK diagnostic / suspended.";
                    _=Accept(controlListener,LinkChannel.Control); _=Accept(dataListener,LinkChannel.Data);
                }
                catch { controlListener?.Stop(); dataListener?.Stop(); throw; }
            }
        }
        private async Task Accept(TcpListener listener,LinkChannel channel)
        {
            while(Running)
            {
                TcpClient socket;
                try { socket=await listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                catch(Exception) { return; }
                lock(sync)
                {
                    if(!running||connections.Count>=4) { socket.Close(); continue; }
                    var c=new FramedConnection(socket,channel,Receive,Lost,e=>Stamp(e,channel),CanReceive,TimingWarningsOnly,RecordTimingWarning); connections.Add(c); c.Start();
                }
            }
        }
        private WireMessage Envelope(string name,WireMessage body) => Message("Envelope","minor",4UL,"sender_id",200UL,"sender_session_id",session,
            "message_seq",1UL,"sent_time_us",NativeClock.NowUs,"clock_id",2UL,"run_id",run,"game_session_id",game,name,body);
        private WireMessage Stamp(WireMessage e,LinkChannel channel)
        {
            lock(sync)
            {
                ulong seq=channel==LinkChannel.Control?++controlTxSeq:++dataTxSeq; Require(seq<=WireCodec.MaximumUint64,6,"Sequence exhausted.");
                ulong now=NativeClock.NowUs; e.Set("message_seq",seq).Set("sent_time_us",now);
                if(e.BodyName=="clock_response")e.Body.Set("unity_send_us",now);
                return e;
            }
        }
        private bool Send(FramedConnection c,string name,WireMessage body)
        { return c!=null&&!c.Closed&&c.TrySend(Envelope(name,body)); }
        private void Error(FramedConnection c,ulong seq,ulong code,string reason)
        {
            RecordFailure((c!=null?c.Channel.ToString():"Unknown")+" protocol error "+code+": "+reason);
            errors++; detail="Suspended / "+reason; suspended=true;
            if(reason.Length>120)reason=reason.Substring(0,120);
            Send(c,"protocol_error",Message("ProtocolError","offending_message_seq",seq,"code",code,"reason",reason));
        }
        private void Receive(FramedConnection c,WireMessage e,ulong received)
        {
            lock(sync)
            {
                try
                {
                    string name=ValidateEnvelope(e,c.Channel,true); var body=e.Body;
                    Require(Same(e.B("run_id"),run),4,"Run ID mismatch.");
                    if(name=="hello") { Hello(c,e,received); return; }
                    Require(c.Attached&&ReferenceEquals(c,c.Channel==LinkChannel.Control?control:data),4,"Unattached/superseded stream.");
                    Require(e.U("sender_id")==piNode&&e.U("clock_id")==piClock&&Same(e.B("sender_session_id"),piSession)&&Same(e.B("game_session_id"),game),4,"Source/game fence mismatch.");
                    Sequence(c,e.U("message_seq"));
                    if(name=="racket_batch") { Admit(body,received); return; }
                    if(name=="clock_request")
                    {
                        Require(body.U("exchange_id")>0&&body.U("pi_send_us")>0,5,"Invalid clock request.");
                        Require(Send(c,"clock_response",Message("ClockResponse","exchange_id",body.U("exchange_id"),"pi_send_us",body.U("pi_send_us"),"unity_receive_us",received,"unity_send_us",received)),9,"Control queue full.");
                    }
                    else if(name=="clock_map")mapping.Install(body,session,2);
                    else if(name=="device_status") { ValidateDevices(body); status=body; lastStatus=received; }
                    else if(name=="command_result")AcceptCommand(body);
                    else if(name=="heartbeat")Require(body.U("heartbeat_seq")>0&&body.U("association_version")==0&&!body.Flag("battery_valid"),5,"Invalid Pi heartbeat.");
                    else if(name=="protocol_error") { detail="Pi error: "+body.Text("reason"); suspended=true; }
                    lastControl=received;
                }
                catch(ProtocolFailure failure) { Error(c,e.U("message_seq"),failure.Code,failure.Message); if(failure.Code==4||failure.Code==6)c.Close(failure.Message); }
                catch(Exception failure) { Error(c,e.U("message_seq"),5,failure.Message); c.Close("Invalid message."); }
            }
        }
        private void Hello(FramedConnection c,WireMessage e,ulong now)
        {
            var h=e.Body; ulong code=0; string reason="PI MOCK transport diagnostic / no live hardware or scored gameplay.";
            if(h.U("role")!=1)code=3;
            else if(!Same(h.B("schema_sha256"),SchemaHash)||!Same(h.B("profile_sha256"),ProfileHash))code=2;
            else if(h.U("input_hz")!=200||h.U("data_port")!=(ulong)DataPort)code=5;
            else if(c.Channel==LinkChannel.Data&&(control?.Attached!=true||!Same(piSession,e.B("sender_session_id"))||piNode!=e.U("sender_id")||piClock!=e.U("clock_id")))code=4;
            if(code==0)
            {
                if(c.Channel==LinkChannel.Control)
                {
                    bool same=Same(piSession,e.B("sender_session_id"));
                    if(same)Require(e.U("message_seq")>controlRxSeq,6,"Control sequence restarted.");
                    var oldControl=control; var oldData=data; control=null; data=null; oldControl?.Close("Control replaced."); oldData?.Close("Control replaced.");
                    if(!same) { controlRxSeq=dataRxSeq=0; batches.Clear(); inputSequences.Clear(); batchHigh=0; }
                    piSession=e.B("sender_session_id"); piNode=e.U("sender_id"); piClock=e.U("clock_id"); control=c; roster=proposedRoster=null; status=null; lastStatus=0; pending=null;
                    mapping.ValueReset(); suspended=true; waiting.Clear();
                }
                else { var old=data; data=null; old?.Close("Data replaced."); data=c; suspended=true; }
                ClearRacketVisuals();
                Sequence(c,e.U("message_seq")); c.Attached=true; lastControl=c.Channel==LinkChannel.Control?now:lastControl;
                detail="Pi attached / MOCK identities must be explicitly installed and resumed.";
            }
            else reason="Handshake rejected / version, hash, role or attachment mismatch.";
            if(!Send(c,"hello_result",Message("HelloResult","accepted",code==0,"code",code,"reason",reason,"role",2UL,"schema_sha256",SchemaHash,"profile_sha256",ProfileHash)))c.Close("Hello response queue full.");
        }
        private void Sequence(FramedConnection c,ulong value)
        {
            ulong previous=c.Channel==LinkChannel.Control?controlRxSeq:dataRxSeq; Require(value>previous,6,"Envelope sequence did not increase.");
            if(c.Channel==LinkChannel.Control)controlRxSeq=value; else dataRxSeq=value;
        }
        private void ValidateDevices(WireMessage b)
        {
            var controllers=b.Messages("controllers").ToArray(); Require(controllers.Length<=4&&b.U("ready_slot_mask")<=15&&b.M("camera")!=null,5,"Invalid device snapshot.");
            ulong previous=0;
            foreach(var controller in controllers)
            {
                Require(controller.U("controller_id")>previous&&controller.B("controller_session_id").Length==16&&controller.M("health")!=null,5,"Invalid controller status."); previous=controller.U("controller_id");
            }
            var camera=b.M("camera"); Require(camera.Items("person_ids").Count<=4&&camera.Items("person_ids").Select(Convert.ToUInt64).Distinct().Count()==camera.Items("person_ids").Count,5,"Invalid camera persons.");
        }
        public bool InstallMockRoster(bool[] rightHands)
        {
            lock(sync)
            {
                if(control?.Attached!=true||!suspended||pending!=null||status==null) { detail="Await control/status; pause before installing mock bindings."; return false; }
                var camera=status.M("camera"); var entries=new List<WireMessage>();
                for(int slot=1;slot<=4;slot++)
                {
                    var source=status.Messages("controllers").FirstOrDefault(c=>c.U("controller_id")==100UL+(ulong)slot);
                    if(source==null||camera.B("tracking_session_id").Length!=16||!camera.Items("person_ids").Any(v=>Convert.ToUInt64(v)==(ulong)slot))
                    { detail="Mock fixture requires controllers 101..104 and explicit persons 1..4."; return false; }
                    entries.Add(Message("PlayerBinding","player_slot",(ulong)slot,"controller_id",source.U("controller_id"),"controller_session_id",source.B("controller_session_id"),
                        "tracking_session_id",camera.B("tracking_session_id"),"person_id",(ulong)slot,"association_version",source.M("health").U("association_version"),"calibration_id",source.U("calibration_id"),"hand",rightHands[slot-1]?1UL:2UL));
                }
                proposedRoster=Message("MatchSetup","command_id",++commandId,"roster_revision",++rosterRevision,"players",List(entries),"diagnostic_mode",false);
                BeginCommand("match_setup",proposedRoster); return true;
            }
        }
        // Explicit reviewed full roster, independent of discovery order and the fixed-ID grid helper.
        public bool InstallReviewedRoster(IReadOnlyList<PiRosterBinding> bindings,out uint expectedRevision,out string reason)
        {
            lock(sync)
            {
                expectedRevision=0;reason="";
                if(control?.Attached!=true||data?.Attached!=true||!suspended||pending!=null||status==null)
                { reason="Wait for both channels/status and pause before applying assignments.";return false; }
                if(bindings==null||bindings.Count!=4) { reason="Confirm all four racket slots first.";return false; }
                var ids=new HashSet<uint>();var people=new HashSet<(Guid,uint)>();var camera=status.M("camera");
                var entries=new List<WireMessage>();
                for(int i=0;i<4;i++)
                {
                    var b=bindings[i];var c=status.Messages("controllers").FirstOrDefault(v=>v.U("controller_id")==b.ControllerId);
                    if(b.Slot!=(uint)i+1||b.ControllerId==0||b.PersonId==0||!ids.Add(b.ControllerId)||!people.Add((b.TrackingSession,b.PersonId)))
                    { reason="Slots, controller IDs and tracker/person identities must be unique.";return false; }
                    if(c==null||!Same(c.B("controller_session_id"),b.BootSession.ToByteArray())||b.AssociationVersion==0||b.CalibrationId==0||c.U("calibration_id")!=b.CalibrationId||c.M("health").U("association_version")!=b.AssociationVersion||
                        camera==null||!Same(camera.B("tracking_session_id"),b.TrackingSession.ToByteArray())||!camera.Items("person_ids").Any(v=>Convert.ToUInt32(v)==b.PersonId))
                    { reason="Racket "+b.ControllerId+": source identity/calibration/person changed. Revalidate the assignment.";return false; }
                    entries.Add(b.ToWire());
                }
                if(rosterRevision>=uint.MaxValue) { reason="Roster revision exhausted; restart the diagnostic.";return false; }
                proposedRoster=Message("MatchSetup","command_id",++commandId,"roster_revision",++rosterRevision,"players",List(entries),"diagnostic_mode",false);
                BeginCommand("match_setup",proposedRoster);
                if(pending==null) { reason=detail;return false; }
                expectedRevision=(uint)rosterRevision;return true;
            }
        }
        public bool Control(ulong operation)
        {
            lock(sync)
            {
                if(pending!=null) { detail="Control not sent: waiting for command "+pending.Body.U("command_id")+" acknowledgement."; return false; }
                if(roster==null) { detail="Control not sent: install the confirmed MOCK roster first."; return false; }
                if(control?.Attached!=true) { detail="Control not sent: Pi control stream is not attached."; return false; }
                if(operation==2)
                {
                    string blocked=CheckResume(NativeClock.NowUs);
                    if(blocked.Length>0) { detail="Resume blocked: "+blocked; return false; }
                }
                suspended=true;
                BeginCommand("control_command",Message("ControlCommand","command_id",++commandId,"operation",operation,"expected_roster_revision",roster.U("roster_revision")));
                return true;
            }
        }
        private void BeginCommand(string name,WireMessage body)
        {
            ulong now=NativeClock.NowUs; pending=new PendingCommand{Body=body,Name=name,Started=now,LastSend=now};
            if(!Send(control,name,body)) { pending=null; detail="Control transmit queue full."; suspended=true; }
            else detail="Awaiting MOCK association/control acknowledgement.";
        }
        private void AcceptCommand(WireMessage result)
        {
            if(pending==null||result.U("command_id")!=pending.Body.U("command_id"))return;
            Require(result.U("kind")== (pending.Name=="match_setup"?1UL:2UL),13,"Wrong acknowledgement kind.");
            Require(result.Flag("accepted")== (result.U("code")==0),13,"Inconsistent command outcome.");
            if(result.Flag("accepted"))
            {
                ulong revision=pending.Name=="match_setup"?proposedRoster.U("roster_revision"):roster.U("roster_revision"); Require(result.U("roster_revision")==revision,7,"Wrong installed roster.");
                if(pending.Name=="match_setup") { roster=proposedRoster; suspended=true; ClearRacketVisuals(); }
                else if(pending.Body.U("operation")==2)suspended=!CanResume(NativeClock.NowUs);
                if(pending.Name=="control_command"&&pending.Body.U("operation")==4)roster=null;
                detail=suspended?"MOCK acknowledged / suspended.":"MOCK exchange active / no-contact diagnostic.";
            }
            else { suspended=true; detail="Pi rejected command: "+result.Text("reason"); }
            pending=null;
        }
        private string CheckResume(ulong now) => ResumeReadiness.Check(control?.Attached==true,data?.Attached==true,roster,status,mapping,now,lastControl,lastStatus);
        private bool CanResume(ulong now) => CheckResume(now).Length==0;
        private bool CanContinuePreview(ulong now) => running&&!suspended&&pending==null&&
            control?.Attached==true&&data?.Attached==true&&roster!=null&&
            (CanResume(now)||ResumeReadiness.AllowsPreviewGrace(TimingWarningsOnly,ResumeReadiness.HasReportedLoss(roster,status),now,readinessInvalidSince));
        private static bool Fresh(ulong now,ulong capture,double maximum,double bound) => capture>0&&(capture>now?(capture-now)<=bound:(now-capture)+bound<=maximum);
        private bool CanReceive(FramedConnection c)
        {
            lock(sync)
            {
                if(!running||!ReferenceEquals(c,data))return true;
                if(!TimingWarningsOnly&&waiting.Count>0&&NativeClock.NowUs-waiting.Peek().Received>=50000) { Overload(); return false; }
                if(TimingWarningsOnly&&data.Queued>=4)return false;
                return waiting.Count<4;
            }
        }
        private void Admit(WireMessage input,ulong now)
        {
            ValidateBatch(input); ulong id=input.U("batch_id"); byte[] bytes=WireCodec.Encode(input);
            foreach(var old in batches.Where(p=>p.Value.Finished>0&&now-p.Value.Finished>2000000).Select(p=>p.Key).ToArray())batches.Remove(old);
            if(batches.TryGetValue(id,out var previous))
            {
                Require(Same(bytes,previous.Bytes),12,"Changed duplicate batch.");
                if(previous.Result!=null)
                {
                    if(TimingWarningsOnly)
                    {
                        if(waiting.Count>=4) { Overload(); return; }
                        // A duplicate consumes one existing ingress slot while reply output
                        // is busy; it never re-evaluates an input or changes the old outcome.
                        waiting.Enqueue(new Batch{Result=previous.Result,Received=now,Replay=true});
                    }
                    else if(!Send(data,"result_batch",previous.Result))Overload();
                }
                return;
            }
            Require(id>batchHigh,6,"Retired/out-of-order batch ID.");
            if(batches.Count>=512||waiting.Count>=4) { Overload(); return; }
            var batch=new Batch{Input=input,Bytes=bytes,Received=now}; batches.Add(id,batch); waiting.Enqueue(batch); batchHigh=id; receivedBatches++;
        }
        private void RecordFailure(string reason) { if(firstFailure.Length==0)firstFailure=reason; }
        public void RecordTimingWarning(string reason)
        {
            lock(sync) { timingWarnings++; lastTimingWarning=reason; }
        }
        internal void SkipDiagnosticTicks(ulong count)
        {
            lock(sync) { Require(TimingWarningsOnly&&count<=WireCodec.MaximumUint64-tick,9,"Invalid diagnostic tick skip."); tick+=count; }
        }
        private void Overload()
        {
            ulong now=NativeClock.NowUs;
            RecordFailure("Data overload: ingress="+waiting.Count+", outgoing="+(data?.Queued??0)+", retained batches="+batches.Count+
                ", oldest ingress="+(waiting.Count>0?now-waiting.Peek().Received:0)+" us, since evaluation="+
                (lastEvaluationUs>0?now-lastEvaluationUs:0)+" us, max evaluation gap="+maxEvaluationGapUs+" us.");
            Error(control,0,9,"Data queue/retention overload; stream suspended."); data?.Close("Data overload.");
        }
        public void EvaluateTick(IRacketInputEvaluator evaluator)
        {
            lock(sync)
            {
                if(!running)return; tick++; ulong now=NativeClock.NowUs;
                if(lastEvaluationUs>0&&now-lastEvaluationUs>maxEvaluationGapUs)maxEvaluationGapUs=now-lastEvaluationUs;
                lastEvaluationUs=now;
                while(waiting.Count>0)
                {
                    now=NativeClock.NowUs;
                    ulong age=now-waiting.Peek().Received; if(age>maxIngressAgeUs)maxIngressAgeUs=age;
                    if(age>=50000)
                    {
                        if(!TimingWarningsOnly) { Overload(); return; }
                        if(!waiting.Peek().AgeWarned)
                        {
                            waiting.Peek().AgeWarned=true;
                            RecordTimingWarning("Input batch waited "+age+" us; stale inputs will receive a technical rejection.");
                        }
                    }
                    if(data==null||data.Closed)return;
                    if(data.Queued>=4)
                    {
                        // Do not finalize an input without reply capacity. Retry at the next
                        // evaluation boundary; its original capture age still controls admission.
                        if(!TimingWarningsOnly&&now-waiting.Peek().Received>=50000)Overload();
                        return;
                    }
                    var batch=waiting.Dequeue();
                    if(batch.Replay)
                    {
                        if(Send(data,"result_batch",batch.Result))sentResults++; else Overload();
                        continue;
                    }
                    var results=new List<WireMessage>(); bool mapped=mapping.TryMap(now,out var piNow,out var error);
                    foreach(var input in batch.Input.Messages("inputs"))
                    {
                        ulong disposition=1,code=0; var binding=roster?.Messages("players").FirstOrDefault(b=>b.U("player_slot")==input.U("player_slot"));
                        var tx=input.M("transaction");
                        if(batch.Input.U("roster_revision")!=(roster?.U("roster_revision")??0)||binding==null||binding.U("controller_id")!=tx.U("controller_id")||!Same(binding.B("controller_session_id"),tx.B("controller_session_id"))||binding.U("association_version")!=input.U("association_version")||binding.U("calibration_id")!=input.U("calibration_id")) { disposition=6; code=7; }
                        else if(!mapped) { disposition=4; code=10; }
                        else if(suspended||!CanResume(now)) { disposition=7; code=11; }
                        else if(input.U("quality")!=1) { disposition=input.U("quality")==3?5UL:4UL; code=input.U("quality")==4?10UL:input.U("quality")==2?14UL:8UL; }
                        else
                        {
                            double bound=error+input.U("time_uncertainty_us");
                            if(now-batch.Received>50000||!Fresh(piNow,input.U("imu_pi_us"),30000,bound)||!Fresh(piNow,input.U("pose_pi_us"),80000,bound)||!Fresh(input.U("fusion_pi_us"),input.U("pose_pi_us"),50000,input.U("time_uncertainty_us"))||Math.Abs((double)((long)input.U("imu_pi_us")-(long)input.U("pose_pi_us")))+bound>25000) { disposition=5; code=8; }
                        }
                        string source=tx.U("controller_id")+":"+Convert.ToBase64String(tx.B("controller_session_id")); inputSequences.TryGetValue(source,out ulong previous);
                        if(disposition!=6)
                        {
                            if(tx.U("request_seq")<=previous) { disposition=4; code=6; }
                            else
                            {
                                Require(inputSequences.ContainsKey(source)||inputSequences.Count<8,9,"Controller sequence retention full.");
                                inputSequences[source]=tx.U("request_seq");
                            }
                        }
                        WireMessage result;
                        if(disposition==1)
                        {
                            result=evaluator.Evaluate(input,tick,piNow,mapping.Value.U("mapping_id"));
                            Require(result!=null&&result.U("sample_id")==input.U("sample_id")&&result.U("player_slot")==input.U("player_slot")&&InputKey(result)==InputKey(input),5,"Evaluator changed input identity.");
                            Require(result.U("disposition")>=1&&result.U("disposition")<=8&&result.M("cue")!=null&&(result.U("disposition")==2)==(result.M("contact")!=null),5,"Evaluator returned an invalid contact/cue outcome.");
                            lastInputs[(int)input.U("player_slot")-1]=input;
                            lastInputTimes[(int)input.U("player_slot")-1]=now;
                        }
                        else result=Message("InputResult","transaction",tx,"sample_id",input.U("sample_id"),"player_slot",input.U("player_slot"),"disposition",disposition,"simulation_tick",tick,
                            "evaluated_pi_us",mapped?piNow:0UL,"unity_mapping_id",mapped?mapping.Value.U("mapping_id"):0UL,"gesture_id",input.M("serve").U("gesture_id"),"serve_disposition",input.M("serve").U("kind")==0?0UL:7UL,"cue",Message("Cue"),"code",code);
                        lastDispositions[(int)input.U("player_slot")-1]=result.U("disposition"); results.Add(result);
                    }
                    batch.Result=Message("ResultBatch","batch_id",batch.Input.U("batch_id"),"roster_revision",batch.Input.U("roster_revision"),"results",List(results)); batch.Finished=now;
                    if(Send(data,"result_batch",batch.Result))sentResults++; else { Overload(); break; }
                }
            }
        }
        public void Maintain()
        {
            lock(sync)
            {
                if(!running)return; ulong now=NativeClock.NowUs;
                foreach(var c in connections.ToArray())if(!c.Attached&&now-c.OpenedUs>1000000)c.Close("Hello deadline expired.");
                if(control?.Attached!=true)return;
                if(now-lastControl>1000000) { control.Close("Connection to Pi lost / control timeout.",transportInterrupted:true); return; }
                string readiness=CheckResume(now);
                if(!suspended&&readiness.Length>0)
                {
                    if(readinessInvalidSince==0)
                    {
                        readinessInvalidSince=now;
                        if(TimingWarningsOnly)RecordTimingWarning("Readiness temporarily unavailable: "+readiness+" Preview has a 1 s grace; input freshness is unchanged.");
                    }
                    if(!ResumeReadiness.AllowsPreviewGrace(TimingWarningsOnly,ResumeReadiness.HasReportedLoss(roster,status),now,readinessInvalidSince))
                    { suspended=true;detail="Suspended / "+readiness; }
                }
                else readinessInvalidSince=0;
                if(pending!=null)
                {
                    if(now-pending.Started>=1000000) { pending=null; suspended=true; detail="Command acknowledgement expired; remain suspended."; }
                    else if(now-pending.LastSend>=250000) { pending.LastSend=now; if(!Send(control,pending.Name,pending.Body))detail="Control queue full; command still pending."; }
                }
                if(now-lastHeartbeat>=250000)
                {
                    lastHeartbeat=now; var heartbeat=Message("Heartbeat","heartbeat_seq",++heartbeatSeq,"state",suspended?4UL:3UL,"control_frames_dropped",droppedHeartbeats);
                    if(!Send(control,"heartbeat",heartbeat))droppedHeartbeats++;
                }
            }
        }
        private void Lost(FramedConnection c,string reason)
        {
            lock(sync)
            {
                connections.Remove(c);
                if(!ReferenceEquals(control,c)&&!ReferenceEquals(data,c))return;
                if(running)
                {
                    string message=c.Channel+" connection closed: "+reason;
                    if(c.TransportInterrupted) { lastDisconnect=message;disconnectCount++; }
                    else RecordFailure(message);
                }
                if(ReferenceEquals(control,c)) { control=null; var old=data; data=null; old?.Close("Control disconnected."); roster=proposedRoster=null; mapping.ValueReset(); pending=null; }
                if(ReferenceEquals(data,c))data=null;
                suspended=true; detail="Suspended / "+reason;
                ClearRacketVisuals();
                // Socket replacement retires work; it never replays input into the new attachment.
                while(waiting.Count>0) { var old=waiting.Dequeue(); old.Finished=NativeClock.NowUs; }
            }
        }
        public void Dispose()
        {
            lock(sync)
            { running=false; controlListener?.Stop(); dataListener?.Stop(); foreach(var c in connections.ToArray())c.Dispose(); detail="Stopped."; }
        }
        internal void StopAfterDiagnosticFailure(string reason)
        {
            lock(sync)
            {
                if(!running)return;
                RecordFailure("Diagnostic worker stopped: "+reason);
                Dispose(); detail="Stopped / diagnostic worker failure.";
            }
        }
    }
}
