using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace MotionTennis.Protocol.V04
{
    public enum LinkChannel { Control, Data }
    public sealed class ProtocolFailure : Exception
    {
        public readonly ulong Code;
        public ProtocolFailure(ulong code,string reason) : base(reason) { Code=code; }
    }
    public static class ProtocolContract
    {
        public static readonly byte[] SchemaHash=WireCodec.HashBytes(WireCodec.SchemaHash);
        public static readonly byte[] ProfileHash=WireCodec.HashBytes(WireCodec.ProfileHash);
        private static readonly HashSet<string> ControlBodies=new HashSet<string>{"hello","hello_result","match_setup","command_result","control_command","clock_request","clock_response","clock_map","heartbeat","device_status","protocol_error"};
        private static readonly HashSet<string> DataBodies=new HashSet<string>{"hello","hello_result","racket_batch","result_batch","protocol_error"};
        private static readonly HashSet<string> PiBodies=new HashSet<string>{"hello","command_result","clock_request","clock_map","heartbeat","device_status","racket_batch","protocol_error"};
        public static WireMessage Message(string type,params object[] fields)
        { var m=new WireMessage(type); for(int i=0;i<fields.Length;i+=2)m.Set((string)fields[i],fields[i+1]); return m; }
        public static List<object> List(IEnumerable<WireMessage> messages) => messages.Cast<object>().ToList();
        public static bool Same(byte[] a,byte[] b) => a!=null&&b!=null&&a.SequenceEqual(b);
        public static void Require(bool condition,ulong code,string reason) { if(!condition)throw new ProtocolFailure(code,reason); }
        public static string ValidateEnvelope(WireMessage e,LinkChannel channel,bool fromPi)
        {
            Require(e.U("major")==0&&e.U("minor")==4,1,"Unsupported protocol version.");
            string body=e.BodyName; Require(body!=null,5,"Exactly one body is required.");
            Require((channel==LinkChannel.Control?ControlBodies:DataBodies).Contains(body),5,"Wrong message channel.");
            Require(fromPi?PiBodies.Contains(body):!PiBodies.Contains(body)||body=="heartbeat"||body=="protocol_error",3,"Wrong sender role.");
            Require(e.U("sender_id")>0&&e.U("clock_id")>0&&e.U("message_seq")>0,4,"Missing source identity.");
            Require(e.B("sender_session_id").Length==16&&e.B("run_id").Length==16,4,"Invalid source/run ID.");
            Require(e.B("game_session_id").Length==(body=="hello"?0:16),4,"Invalid game session ID.");
            return body;
        }
        public static void ValidateBatch(WireMessage b)
        {
            var inputs=b.Messages("inputs").ToArray(); Require(b.U("batch_id")>0&&b.U("roster_revision")>0&&inputs.Length>=1&&inputs.Length<=8,5,"Invalid batch header/count.");
            var identities=new HashSet<string>(); var perController=new Dictionary<ulong,int>();
            foreach(var input in inputs)
            {
                var tx=input.M("transaction"); Require(tx!=null&&tx.U("controller_id")>0&&tx.B("controller_session_id").Length==16&&tx.U("request_seq")>0,5,"Invalid input transaction.");
                Require(input.U("sample_id")>0&&input.U("player_slot")>=1&&input.U("player_slot")<=4&&input.U("association_version")>0,5,"Invalid input identity.");
                string key=InputKey(input); Require(identities.Add(key),5,"Duplicate input within batch.");
                ulong id=tx.U("controller_id"); perController.TryGetValue(id,out int count); Require(count<2,5,"More than two inputs per controller."); perController[id]=count+1;
                ulong quality=input.U("quality"); Require(quality>=1&&quality<=6&&input.M("serve")!=null,5,"Explicit quality/serve required.");
                var gesture=input.M("serve"); bool none=gesture.U("kind")==0;
                Require(none?gesture.U("gesture_id")==0&&gesture.U("observed_pi_us")==0:gesture.U("gesture_id")>0&&gesture.U("observed_pi_us")>0,5,"Inconsistent gesture.");
                if(quality==1)
                {
                    var pose=input.M("pose"); Require(pose!=null&&pose.M("position_m")!=null&&pose.M("orientation")!=null,5,"Valid input requires pose.");
                    var p=pose.M("position_m"); Require(Math.Abs(p.D("x"))<=3&&Math.Abs(p.D("y"))<=3&&Math.Abs(p.D("z"))<=3,5,"Position exceeds profile.");
                    var q=pose.M("orientation"); double norm=SquaredLength(q)+q.D("w")*q.D("w");
                    Require(Math.Abs(Math.Sqrt(norm)-1)<=.001,5,"Invalid orientation norm.");
                    Require(input.U("calibration_id")>0&&input.U("pose_frame_id")>0&&input.U("controller_mapping_id")>0&&input.U("tracking_mapping_id")>0&&input.U("imu_pi_us")>0&&input.U("pose_pi_us")>0&&input.U("fusion_pi_us")>0,5,"Missing capture provenance.");
                }
                if(input.Flag("velocity_valid"))
                {
                    var linear=input.M("linear_velocity_m_s"); var angular=input.M("angular_velocity_rad_s");
                    Require(linear!=null&&angular!=null&&SquaredLength(linear)<=10000&&SquaredLength(angular)<=10000,5,"Invalid velocity.");
                }
            }
        }
        private static double SquaredLength(WireMessage v) => v.D("x")*v.D("x")+v.D("y")*v.D("y")+v.D("z")*v.D("z");
        public static string InputKey(WireMessage input)
        { var t=input.M("transaction"); return t.U("controller_id")+":"+Convert.ToBase64String(t.B("controller_session_id"))+":"+t.U("request_seq"); }
    }
    public static class NativeClock
    {
        public static ulong NowUs
        {
            get { long t=Stopwatch.GetTimestamp(), f=Stopwatch.Frequency; return checked((ulong)(t/f)*1000000+(ulong)((t%f)*1000000/f)); }
        }
    }
    public sealed class UnityClockMapping
    {
        public WireMessage Value { get; private set; }
        public void ValueReset() => Value=null;
        public void Install(WireMessage m,byte[] session,ulong clock)
        {
            ProtocolContract.Require(ProtocolContract.Same(m.B("unity_session_id"),session)&&m.U("unity_clock_id")==clock,10,"Clock map targets another source.");
            ProtocolContract.Require(m.U("mapping_id")>0&&m.D("rate")>.99&&m.D("rate")<1.01&&m.U("uncertainty_us")<=2000&&m.U("valid_until_pi_us")>m.U("pi_anchor_us")&&m.U("valid_until_pi_us")-m.U("pi_anchor_us")<=5000000,10,"Invalid clock map bounds.");
            if(Value!=null) ProtocolContract.Require(m.U("mapping_id")>Value.U("mapping_id"),6,"Clock map identity did not increase.");
            Value=m;
        }
        public bool TryMap(ulong unityUs,out ulong piUs,out double uncertainty)
        {
            piUs=0; uncertainty=double.PositiveInfinity; var m=Value; if(m==null)return false;
            long delta=(long)unityUs-(long)m.U("unity_anchor_us");
            piUs=(ulong)m.U("pi_anchor_us"); long scaled=(long)Math.Round(delta*m.D("rate"),MidpointRounding.ToEven);
            if(scaled<0&&(ulong)(-scaled)>piUs)return false;
            piUs=scaled>=0?piUs+(ulong)scaled:piUs-(ulong)(-scaled);
            if(piUs>WireCodec.MaximumUint64)return false;
            uncertainty=m.U("uncertainty_us")+Math.Abs((double)delta)*m.U("rate_uncertainty_ppb")/1000000000.0+.5;
            return piUs<=m.U("valid_until_pi_us")&&uncertainty<=2000;
        }
    }
}
