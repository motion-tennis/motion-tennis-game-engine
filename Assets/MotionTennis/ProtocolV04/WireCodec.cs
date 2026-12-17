using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MotionTennis.Protocol.V04
{
    // Schema-specific canonical Protobuf subset. No Unity API, JSON wire format or native layout.
    public sealed class WireMessage
    {
        public readonly string Type;
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public WireMessage(string type) { Type = type; }
        public WireMessage Set(string key, object value) { Values[key] = value; return this; }
        public bool Has(string key) => Values.ContainsKey(key);
        public ulong U(string key) => Values.TryGetValue(key,out var v) ? Convert.ToUInt64(v) : 0;
        public double D(string key) => Values.TryGetValue(key,out var v) ? Convert.ToDouble(v) : 0;
        public bool Flag(string key) => U(key) != 0;
        public byte[] B(string key) => Values.TryGetValue(key,out var v) ? (byte[])v : Array.Empty<byte>();
        public string Text(string key) => Values.TryGetValue(key,out var v) ? (string)v : "";
        public WireMessage M(string key) => Values.TryGetValue(key,out var v) ? (WireMessage)v : null;
        public List<object> Items(string key) => Values.TryGetValue(key,out var v) ? (List<object>)v : new List<object>();
        public IEnumerable<WireMessage> Messages(string key) => Items(key).Cast<WireMessage>();
        public string BodyName { get { foreach(var k in Values.Keys)if(WireSchema.BodyNames.Contains(k))return k; return null; } }
        public WireMessage Body => BodyName == null ? null : M(BodyName);
    }
    internal sealed class WireField
    {
        internal int Number;
        internal string Name, Type;
        internal bool Repeated, Oneof;
    }
    internal static class WireSchema
    {
        internal static readonly Dictionary<string, List<WireField>> Messages = new Dictionary<string, List<WireField>>();
        internal static readonly Dictionary<string, Dictionary<int,WireField>> FieldsByNumber = new Dictionary<string, Dictionary<int,WireField>>();
        internal static readonly Dictionary<string, HashSet<string>> FieldNames = new Dictionary<string, HashSet<string>>();
        internal static readonly Dictionary<string, HashSet<ulong>> Enums = new Dictionary<string, HashSet<ulong>>();
        internal static readonly HashSet<string> BodyNames = new HashSet<string> { "hello","hello_result","match_setup","command_result","control_command","clock_request","clock_response","clock_map","heartbeat","device_status","racket_batch","result_batch","protocol_error" };
        static WireSchema() { GeneratedSchema.Register(); }
        internal static void AddEnum(string name, ulong[] values) => Enums.Add(name,new HashSet<ulong>(values));
        internal static void AddMessage(string name, string spec)
        {
            var fields=spec.Split(';').Select(row => { var p = row.Split(','); return new WireField { Number=int.Parse(p[0]),Name=p[1],Type=p[2],Repeated=p[3]=="1",Oneof=p[4]=="1" }; }).ToList();
            Messages.Add(name,fields);
            FieldsByNumber.Add(name,fields.ToDictionary(f=>f.Number));
            FieldNames.Add(name,new HashSet<string>(fields.Select(f=>f.Name)));
        }
        internal static int Kind(WireField f) => f.Type=="float" ? 5 : f.Type=="double" ? 1 :
            f.Type=="bytes" || f.Type=="string" || Messages.ContainsKey(f.Type) || f.Repeated ? 2 : 0;
    }
    public static class WireCodec
    {
        public const int MaximumEnvelopeBytes = 8192;
        public const ulong MaximumUint64 = (1UL<<56)-1;
        public static string SchemaHash => GeneratedSchema.SchemaHash;
        public static string ProfileHash => GeneratedSchema.ProfileHash;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false,true);
        public static byte[] HashBytes(string hex) => Enumerable.Range(0,hex.Length/2).Select(i => Convert.ToByte(hex.Substring(i*2,2),16)).ToArray();
        public static byte[] Encode(WireMessage message)
        {
            using (var stream = new MemoryStream())
            {
                WriteMessage(stream,message,0);
                if (stream.Length>MaximumEnvelopeBytes) throw new FormatException("Envelope exceeds 8192 bytes.");
                return stream.ToArray();
            }
        }
        public static WireMessage Decode(byte[] payload, string type="Envelope")
        {
            if (payload.Length==0 || payload.Length>MaximumEnvelopeBytes) throw new FormatException("Invalid envelope length.");
            int offset=0; var result=ReadMessage(payload,ref offset,payload.Length,type,0);
            byte[] canonical=Encode(result);
            if (!canonical.SequenceEqual(payload))
            {
                int first=0; while(first<canonical.Length&&first<payload.Length&&canonical[first]==payload[first])first++;
                throw new FormatException("Noncanonical "+type+" encoding at byte "+first+"; received length="+payload.Length+", canonical length="+canonical.Length+".");
            }
            return result;
        }
        private static void Varint(Stream stream, ulong value)
        { while (value>=128) { stream.WriteByte((byte)((value&127)|128)); value>>=7; } stream.WriteByte((byte)value); }
        private static ulong ReadVarint(byte[] data, ref int at, int end)
        {
            ulong value=0; int start=at;
            for (int shift=0;shift<70;shift+=7)
            {
                if (at>=end) throw new FormatException("Truncated varint.");
                byte b=data[at++]; if (shift==63 && b>1) throw new FormatException("Varint overflow.");
                value|=(ulong)(b&127)<<shift;
                if ((b&128)==0) { if (at-start>1 && b==0) throw new FormatException("Overlong varint."); return value; }
            }
            throw new FormatException("Varint overflow.");
        }
        private static int Length(byte[] data,ref int at,int end)
        { ulong n=ReadVarint(data,ref at,end); if (n>(ulong)(end-at)) throw new FormatException("Truncated field."); return (int)n; }
        private static void WriteMessage(Stream s,WireMessage message,int depth)
        {
            if (depth>12 || !WireSchema.Messages.TryGetValue(message.Type,out var fields)) throw new FormatException("Unknown/deep message.");
            foreach(var key in message.Values.Keys)
                if(!WireSchema.FieldNames[message.Type].Contains(key))throw new FormatException("Unknown field.");
            bool oneof=false;
            foreach(var field in fields)
                if(field.Oneof&&message.Has(field.Name)) { if(oneof)throw new FormatException("Multiple oneof bodies."); oneof=true; }
            foreach (var f in fields)
            {
                if (!message.Values.TryGetValue(f.Name,out var v)) continue;
                if (f.Repeated)
                {
                    var items=(List<object>)v;
                    if (WireSchema.Messages.ContainsKey(f.Type)) foreach (var item in items) WriteField(s,f,item,depth);
                    else if (items.Count>0) using (var packed=new MemoryStream()) { foreach (var item in items) Scalar(packed,f,item); Tag(s,f.Number,2); Bytes(s,packed.ToArray()); }
                }
                else if (WireSchema.Messages.ContainsKey(f.Type) || !DefaultValue(f,v)) WriteField(s,f,v,depth);
            }
        }
        private static bool DefaultValue(WireField f,object v) => f.Type=="bytes" ? ((byte[])v).Length==0 : f.Type=="string" ? ((string)v).Length==0 : Convert.ToDouble(v)==0;
        private static void Tag(Stream s,int number,int kind) => Varint(s,(ulong)((number<<3)|kind));
        private static void Bytes(Stream s,byte[] data) { Varint(s,(ulong)data.Length); s.Write(data,0,data.Length); }
        private static void WriteField(Stream s,WireField f,object value,int depth)
        {
            Tag(s,f.Number,WireSchema.Kind(f));
            if (WireSchema.Messages.ContainsKey(f.Type)) { using (var nested=new MemoryStream()) { WriteMessage(nested,(WireMessage)value,depth+1); Bytes(s,nested.ToArray()); } }
            else if (f.Type=="bytes") Bytes(s,(byte[])value);
            else if (f.Type=="string") { var b=Utf8.GetBytes((string)value); if (b.Length>128 || ((string)value).Contains("\0")) throw new FormatException("Invalid reason."); Bytes(s,b); }
            else Scalar(s,f,value);
        }
        private static void Scalar(Stream s,WireField f,object value)
        {
            if (f.Type=="float" || f.Type=="double")
            {
                double d=Convert.ToDouble(value); if (double.IsNaN(d)||double.IsInfinity(d)) throw new FormatException("Nonfinite number.");
                if (f.Type=="float" && (float.IsNaN((float)d)||float.IsInfinity((float)d))) throw new FormatException("Float overflow.");
                byte[] b=f.Type=="float" ? BitConverter.GetBytes((float)d) : BitConverter.GetBytes(d);
                if (!BitConverter.IsLittleEndian) Array.Reverse(b); s.Write(b,0,b.Length); return;
            }
            if (f.Type=="sint32") { int n=Convert.ToInt32(value); Varint(s,(uint)((n<<1)^(n>>31))); return; }
            ulong v=Convert.ToUInt64(value);
            ValidateUnsigned(f,v);
            Varint(s,v);
        }
        private static void ValidateUnsigned(WireField f,ulong v)
        {
            if ((f.Type=="uint64" && v>MaximumUint64) || (f.Type=="uint32" && v>uint.MaxValue) ||
                (f.Type=="bool" && v>1) || (WireSchema.Enums.TryGetValue(f.Type,out var e) && !e.Contains(v))) throw new FormatException("Invalid numeric field.");
        }
        private static WireMessage ReadMessage(byte[] data,ref int at,int end,string type,int depth)
        {
            if (depth>12) throw new FormatException("Message nesting exceeded.");
            var message=new WireMessage(type); var fields=WireSchema.FieldsByNumber[type]; int previous=0; bool oneof=false;
            while (at<end)
            {
                ulong tag=ReadVarint(data,ref at,end); int number=(int)(tag>>3),kind=(int)(tag&7);
                if (!fields.TryGetValue(number,out var f)) throw new FormatException(type+": unknown field "+number+".");
                if (number<previous) throw new FormatException(type+"."+f.Name+": field order is not canonical.");
                if (message.Has(f.Name)&&(!f.Repeated || !WireSchema.Messages.ContainsKey(f.Type))) throw new FormatException(type+"."+f.Name+": duplicate field.");
                if (kind!=WireSchema.Kind(f)) throw new FormatException(type+"."+f.Name+": wire kind "+kind+", expected "+WireSchema.Kind(f)+".");
                if(f.Oneof) { if(oneof)throw new FormatException("Multiple oneof bodies."); oneof=true; }
                previous=number;
                object value;
                if (WireSchema.Messages.ContainsKey(f.Type)) { int n=Length(data,ref at,end); value=ReadMessage(data,ref at,at+n,f.Type,depth+1); }
                else if (kind==2)
                {
                    int n=Length(data,ref at,end),stop=at+n;
                    if (f.Repeated) { var list=new List<object>(); while (at<stop) list.Add(ReadScalar(data,ref at,stop,f)); value=list; }
                    else { var b=new byte[n]; Array.Copy(data,at,b,0,n); at=stop; value=f.Type=="string" ? (object)Utf8.GetString(b) : b; }
                }
                else value=ReadScalar(data,ref at,end,f);
                if (f.Repeated && WireSchema.Messages.ContainsKey(f.Type))
                { if (!message.Has(f.Name)) message.Set(f.Name,new List<object>()); message.Items(f.Name).Add(value); }
                else message.Set(f.Name,value);
            }
            return message;
        }
        private static object ReadScalar(byte[] data,ref int at,int end,WireField f)
        {
            if (f.Type=="float" || f.Type=="double")
            {
                int n=f.Type=="float" ? 4 : 8; if (end-at<n) throw new FormatException("Truncated float.");
                double d;
                if(BitConverter.IsLittleEndian)d=n==4?BitConverter.ToSingle(data,at):BitConverter.ToDouble(data,at);
                else { var b=new byte[n]; Array.Copy(data,at,b,0,n); Array.Reverse(b); d=n==4?BitConverter.ToSingle(b,0):BitConverter.ToDouble(b,0); }
                at+=n;
                if (double.IsNaN(d)||double.IsInfinity(d)) throw new FormatException("Nonfinite float."); return d;
            }
            ulong v=ReadVarint(data,ref at,end);
            if (f.Type=="sint32") { if (v>uint.MaxValue) throw new FormatException("sint32 overflow."); return (int)((long)(v>>1)^-(long)(v&1)); }
            // Validate directly; a throwaway stream/buffer for every integer used to
            // generate avoidable garbage at four controllers x 200 Hz.
            ValidateUnsigned(f,v);
            return v;
        }
    }
}
