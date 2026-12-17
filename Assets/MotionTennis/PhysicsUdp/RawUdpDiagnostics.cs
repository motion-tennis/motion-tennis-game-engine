using System.Text;

namespace MotionTennis.PhysicsUdp
{
    public sealed class RawUdpFrame
    {
        // Historical name retained. This transport view now works in Protobuf mode too,
        // including rejected inbound packets and successful schema-compliant ACK sends.
        public long Received { get; internal set; }
        public long RawAcksSent { get; internal set; }
        public long ProtobufAcksSent { get; internal set; }
        public long AcksSent => RawAcksSent+ProtobufAcksSent;
        public long HellosSent { get; internal set; }
        public long AcksReceived { get; internal set; }
        public ulong LastReceivedUs { get; internal set; }
        public int LastBytes { get; internal set; }
        public string LastPeer { get; internal set; }
        public string LastPreview { get; internal set; }
        public string LastDecoded { get; internal set; }
        public string LastDecision { get; internal set; }
        public string LastHex { get; internal set; }
        public string LastSentPeer { get; internal set; }
        public int LastSentBytes { get; internal set; }
        public string LastSentSummary { get; internal set; }
        public string LastSentHex { get; internal set; }
        public string LastAckPeer { get; internal set; }
        public int LastAckBytes { get; internal set; }
        public string LastAckSummary { get; internal set; }
        public string LastAckHex { get; internal set; }
    }
    public static class RawUdpDiagnostics
    {
        public const string Greeting="Hallo";
        public const string Acknowledgement="ACK";
        public static bool IsAcknowledgement(byte[] data) => data!=null&&data.Length==3&&data[0]==65&&data[1]==67&&data[2]==75;
        public static string Preview(byte[] data)
        {
            if(data==null||data.Length==0)return "<empty datagram>";
            int count=System.Math.Min(240,data.Length);
            string text=Encoding.UTF8.GetString(data,0,count);
            var result=new StringBuilder();
            foreach(char c in text)
            {
                if(c=='\n')result.Append("\\n");else if(c=='\r')result.Append("\\r");else if(c=='\t')result.Append("\\t");
                else if(char.IsControl(c))result.Append("\\u"+((int)c).ToString("x4"));else result.Append(c);
            }
            if(count<data.Length)result.Append(" ... [preview truncated]");
            return result.ToString();
        }
    }
}
