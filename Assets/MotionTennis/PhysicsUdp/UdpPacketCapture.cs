using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace MotionTennis.PhysicsUdp
{
    public readonly struct PacketDecision
    {
        public readonly string Outcome,Detail,Decoded;
        public PacketDecision(string outcome,string detail="",string decoded="") { Outcome=outcome;Detail=detail;Decoded=decoded; }
    }
    public sealed class CapturedDatagram
    {
        public long Index,ElapsedUs;
        public string Direction,PeerAddress,Hex,Outcome,Detail,Decoded;
        public int PeerPort,DatagramBytes,CapturedBytes;
    }
    public sealed class UdpCaptureSnapshot
    {
        public string StartedUtc;
        public long ElapsedUs,Rx,Tx;
        public bool Active;
        public CapturedDatagram[] Packets;
        public KeyValuePair<string,long>[] Outcomes,Peers;
    }
    // Bounded in-memory instrumentation. No file IO, Unity API, or changed packet policy
    // on the socket worker. Rejected peers and malformed datagrams are recorded too.
    public sealed class UdpPacketCapture
    {
        private readonly object gate=new object();
        private readonly List<CapturedDatagram> first=new List<CapturedDatagram>();
        private readonly Queue<CapturedDatagram> tail=new Queue<CapturedDatagram>();
        private readonly Dictionary<string,CapturedDatagram> examples=new Dictionary<string,CapturedDatagram>();
        private readonly Dictionary<string,long> outcomes=new Dictionary<string,long>(),peers=new Dictionary<string,long>();
        private ulong started,deadline,stopped;
        private bool active;
        private string startedUtc="";
        private long index,rx,tx;
        public bool Active { get { lock(gate) { Refresh();return active; } } }
        public long RxCount { get { lock(gate)return rx; } }
        public long TxCount { get { lock(gate)return tx; } }
        public void Start(int seconds=15)
        {
            lock(gate)
            {
                started=PhysicsClock.NowUs;deadline=started+(ulong)Math.Max(1,Math.Min(60,seconds))*1000000;stopped=0;
                startedUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);active=true;index=rx=tx=0;
                first.Clear();tail.Clear();examples.Clear();outcomes.Clear();peers.Clear();
            }
        }
        private void Refresh() { if(active&&PhysicsClock.NowUs>=deadline) { active=false;stopped=deadline; } }
        public void Stop() { lock(gate) { Refresh();if(active) { active=false;stopped=PhysicsClock.NowUs; } } }
        private static void Count(Dictionary<string,long> counts,string key,int maximum)
        {
            if(!counts.ContainsKey(key)&&counts.Count>=maximum)key="other";
            counts.TryGetValue(key,out long value);counts[key]=value+1;
        }
        public void Record(string direction,IPEndPoint peer,byte[] bytes,PacketDecision decision)
        {
            lock(gate)
            {
                Refresh();if(!active)return;
                if(direction=="RX")rx++;else tx++;
                string kind=direction+"/"+decision.Outcome;
                Count(outcomes,kind,32);Count(peers,direction+"/"+peer,16);
                int length=Math.Min(2048,bytes.Length);
                var record=new CapturedDatagram{Index=++index,ElapsedUs=(long)(PhysicsClock.NowUs-started),Direction=direction,
                    PeerAddress=peer.Address.ToString(),PeerPort=peer.Port,DatagramBytes=bytes.Length,CapturedBytes=length,
                    Hex=length==0?"":BitConverter.ToString(bytes,0,length).Replace("-","").ToLowerInvariant(),Outcome=decision.Outcome,
                    Detail=decision.Detail??"",Decoded=decision.Decoded??""};
                if(first.Count<64)first.Add(record);
                if(examples.Count<32&&!examples.ContainsKey(kind))examples[kind]=record;
                tail.Enqueue(record);if(tail.Count>416)tail.Dequeue();
            }
        }
        public UdpCaptureSnapshot Snapshot()
        {
            lock(gate)
            {
                Refresh();var records=first.Concat(examples.Values).Concat(tail).GroupBy(p=>p.Index).Select(g=>g.First()).OrderBy(p=>p.Index).ToArray();
                return new UdpCaptureSnapshot{StartedUtc=startedUtc,ElapsedUs=started==0?0:(long)((active?PhysicsClock.NowUs:stopped)-started),
                    Rx=rx,Tx=tx,Active=active,Packets=records,Outcomes=outcomes.ToArray(),Peers=peers.ToArray()};
            }
        }
        public static string Describe(PhysicsEnvelope e)
        {
            string header="session="+e.Session+", seq="+e.Sequence;
            var input=e.Input;
            if(input!=null)
            {
                var id=input.Identity;var q=input.Orientation;
                double norm=Math.Sqrt((double)q.X*q.X+(double)q.Y*q.Y+(double)q.Z*q.Z+(double)q.W*q.W);
                return header+", racket_input: run="+id.Run+", pi="+id.PiSession+", controller="+id.Controller+", boot="+id.Boot+
                    ", request="+id.Request+", sample="+id.Sample+", slot="+id.Slot+", association="+id.Association+", calibration="+id.Calibration+
                    ", quality="+input.Quality+", orientation_valid="+input.OrientationValid+", quaternion_norm="+norm.ToString("G9",CultureInfo.InvariantCulture)+
                    ", position_valid="+input.PositionValid+", person="+input.Person+", frame="+input.CameraFrame+
                    ", capture_pi_us="+input.CapturePiUs+", fusion_pi_us="+input.FusionPiUs+", gesture="+input.Gesture;
            }
            var s=e.Status;
            return header+", pi_status: pi="+s.PiSession+", camera="+s.CameraConnected+", controllers=["+
                string.Join(";",s.Controllers.Select(c=>c.Controller+" -> slot "+c.Slot+" connected="+c.Connected))+"], inputs_sent="+s.InputsSent;
        }
        public static string InputProblem(PhysicsInput input)
        {
            var id=input.Identity;
            if(!id.Valid)return "Missing/invalid identity: run, Pi session, controller, boot, request, sample, association, calibration must be nonzero; slot must be 1..4.";
            if(!input.Grip.Finite)return "Grip contains NaN/Infinity.";
            if(!input.Orientation.IsUnit)return "Quaternion contains non-finite values or squared norm differs from 1 by >=0.01.";
            if(!input.AngularVelocity.Finite||input.LinearVelocityValid&&!input.LinearVelocity.Finite)return "Non-finite velocity.";
            if(input.Quality<1||input.Quality>3)return "Unknown/unspecified quality "+input.Quality+"; expected 1..3.";
            if(input.CapturePiUs==0||input.FusionPiUs<input.CapturePiUs)return "Missing capture time, or fusion_pi_us precedes capture_pi_us.";
            if(!input.Valid)return "Serve observation is inconsistent (candidate, gesture ID or onset time).";
            if(!input.OrientationValid)return "orientation_valid=false: input cannot supply a usable racket orientation.";
            if(input.Quality==3)return "Sensor saturation reported (quality=3).";
            return "";
        }
        // Call on an export task, never on the socket or Unity render thread.
        public static void WriteJson(string path,UdpCaptureSnapshot snapshot,IDictionary<string,string> metadata)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var w=new StreamWriter(path,false,new UTF8Encoding(false)))
            {
                w.Write("{\n\"format\":\"motion-tennis-udp-capture-v1\",\n\"metadata\":{");bool comma=false;
                foreach(var pair in metadata) { if(comma)w.Write(',');String(w,pair.Key);w.Write(':');String(w,pair.Value);comma=true; }
                w.Write("},\n\"started_utc\":");String(w,snapshot.StartedUtc);
                w.Write(",\n\"elapsed_us\":"+snapshot.ElapsedUs+",\n\"rx_datagrams\":"+snapshot.Rx+",\n\"tx_datagrams\":"+snapshot.Tx+
                    ",\n\"active\":"+(snapshot.Active?"true":"false")+",\n\"retention\":\"first 64, first example per outcome (max 32), latest 416; max 2048 bytes per datagram\",");
                Counts(w,"outcomes",snapshot.Outcomes);w.Write(',');Counts(w,"peers",snapshot.Peers);
                w.Write(",\n\"packets\":[");comma=false;
                foreach(var p in snapshot.Packets)
                {
                    if(comma)w.Write(',');comma=true;
                    w.Write("\n{\"index\":"+p.Index+",\"elapsed_us\":"+p.ElapsedUs+",\"direction\":");String(w,p.Direction);
                    w.Write(",\"peer_address\":");String(w,p.PeerAddress);w.Write(",\"peer_port\":"+p.PeerPort+
                        ",\"datagram_bytes\":"+p.DatagramBytes+",\"captured_bytes\":"+p.CapturedBytes+",\"outcome\":");String(w,p.Outcome);
                    w.Write(",\"detail\":");String(w,p.Detail);w.Write(",\"decoded\":");String(w,p.Decoded);
                    w.Write(",\"hex\":");String(w,p.Hex);w.Write('}');
                }
                w.Write("\n]}\n");
            }
        }
        private static void Counts(TextWriter w,string name,KeyValuePair<string,long>[] counts)
        {
            w.Write('\n');String(w,name);w.Write(":{");bool comma=false;
            foreach(var pair in counts) { if(comma)w.Write(',');comma=true;String(w,pair.Key);w.Write(':');w.Write(pair.Value.ToString(CultureInfo.InvariantCulture)); }w.Write('}');
        }
        private static void String(TextWriter w,string value)
        {
            w.Write('"');foreach(char c in value??"")
            {
                switch(c)
                {
                    case '"':w.Write("\\\"");break;case '\\':w.Write("\\\\");break;case '\n':w.Write("\\n");break;
                    case '\r':w.Write("\\r");break;case '\t':w.Write("\\t");break;
                    default:if(c<32)w.Write("\\u"+((int)c).ToString("x4",CultureInfo.InvariantCulture));else w.Write(c);break;
                }
            }w.Write('"');
        }
    }
}
