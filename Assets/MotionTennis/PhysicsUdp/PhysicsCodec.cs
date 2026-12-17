using System;
using System.Collections.Generic;
using System.IO;

namespace MotionTennis.PhysicsUdp
{
    // Bounded Protobuf wire subset used by the physics team's dependency-free codec.
    // Unknown fields are skipped, as in that codec. No TCP prefix, UUID or old-schema fallback.
    public static class PhysicsCodec
    {
        public const int MaximumDatagramBytes=1200;
        public const ulong MaximumInteger=(1UL<<56)-1;
        public const string SchemaSha256="66b54f4cc7755f1e39bb2f514c3cce7af0fce0b664e036d18bfb851e1cf264de";
        private sealed class Reader
        {
            private readonly byte[] data;
            private readonly int end;
            private int at;
            public Reader(byte[] value,int start,int length) { data=value;at=start;end=start+length; }
            public bool More => at<end;
            public ulong UInt()
            {
                ulong result=0;
                for(int shift=0;shift<56;shift+=7)
                {
                    if(at>=end)throw new FormatException("Truncated varint.");
                    byte b=data[at++];result|=(ulong)(b&127)<<shift;
                    if((b&128)==0)return result;
                }
                throw new FormatException("Integer exceeds the physics contract's 56-bit limit.");
            }
            public uint UInt32() { ulong n=UInt();if(n>uint.MaxValue)throw new FormatException("uint32 overflow.");return (uint)n; }
            public bool Flag() { ulong n=UInt();if(n>1)throw new FormatException("Invalid boolean.");return n==1; }
            public int Tag(out int kind)
            {
                ulong tag=UInt();kind=(int)(tag&7);int field=(int)(tag>>3);
                if(field<1||tag>>3>536870911)throw new FormatException("Invalid field number.");return field;
            }
            public void Need(int actual,int expected) { if(actual!=expected)throw new FormatException("Unexpected wire type "+actual+"; expected "+expected+"."); }
            public float Single()
            {
                if(end-at<4)throw new FormatException("Truncated float.");
                byte[] bytes={data[at],data[at+1],data[at+2],data[at+3]};at+=4;
                if(!BitConverter.IsLittleEndian)Array.Reverse(bytes);return BitConverter.ToSingle(bytes,0);
            }
            public Reader Message()
            {
                ulong length=UInt();if(length>(ulong)(end-at))throw new FormatException("Truncated message.");
                var child=new Reader(data,at,(int)length);at+=(int)length;return child;
            }
            public void Skip(int kind)
            {
                if(kind==0) { UInt();return; }
                if(kind==2) { Message();return; }
                int length=kind==1?8:kind==5?4:-1;
                if(length<0||end-at<length)throw new FormatException("Unsupported or truncated wire value.");at+=length;
            }
        }
        private static Float4 Vector(Reader r,bool quaternion)
        {
            float x=0,y=0,z=0,w=0;
            while(r.More)
            {
                int f=r.Tag(out int k);
                if(f>=1&&f<=(quaternion?4:3))
                { r.Need(k,5);float v=r.Single();if(f==1)x=v;else if(f==2)y=v;else if(f==3)z=v;else w=v; }
                else r.Skip(k);
            }
            return new Float4(x,y,z,w);
        }
        private static Float3 Vector3(Reader r) { var v=Vector(r,false);return new Float3(v.X,v.Y,v.Z); }
        private static PhysicsIdentity Identity(Reader r)
        {
            ulong run=0,pi=0,boot=0,request=0,sample=0;uint controller=0,slot=0,association=0,calibration=0;
            while(r.More)
            {
                int f=r.Tag(out int k);if(f<1||f>9) { r.Skip(k);continue; }r.Need(k,0);
                switch(f)
                {
                    case 1:run=r.UInt();break;case 2:pi=r.UInt();break;case 3:controller=r.UInt32();break;
                    case 4:boot=r.UInt();break;case 5:request=r.UInt();break;case 6:sample=r.UInt();break;
                    case 7:slot=r.UInt32();break;case 8:association=r.UInt32();break;case 9:calibration=r.UInt32();break;
                }
            }
            return new PhysicsIdentity(run,pi,controller,boot,request,sample,slot,association,calibration);
        }
        private static PhysicsInput Input(Reader r)
        {
            var value=new PhysicsInput();
            while(r.More)
            {
                int f=r.Tag(out int k);
                if(f<1||f>18) { r.Skip(k);continue; }
                r.Need(k,f==1||f==7||f==10||f==12||f==13?2:0);
                switch(f)
                {
                    case 1:value.Identity=Identity(r.Message());break;case 2:value.ImuSourceUs=r.UInt();break;
                    case 3:value.CapturePiUs=r.UInt();break;case 4:value.FusionPiUs=r.UInt();break;
                    case 5:value.CameraFrame=r.UInt();break;case 6:value.Person=r.UInt32();break;
                    case 7:value.Grip=Vector3(r.Message());break;case 8:value.PositionValid=r.Flag();break;
                    case 9:value.DepthMeasured=r.Flag();break;case 10:value.Orientation=Vector(r.Message(),true);break;
                    case 11:value.OrientationValid=r.Flag();break;case 12:value.AngularVelocity=Vector3(r.Message());break;
                    case 13:value.LinearVelocity=Vector3(r.Message());break;case 14:value.LinearVelocityValid=r.Flag();break;
                    case 15:value.Quality=r.UInt32();break;case 16:value.ServeCandidate=r.Flag();break;
                    case 17:value.Gesture=r.UInt32();break;case 18:value.ServeOnsetPiUs=r.UInt();break;
                }
            }
            return value;
        }
        private static PhysicsControllerStatus Controller(Reader r)
        {
            var c=new PhysicsControllerStatus();
            while(r.More)
            {
                int f=r.Tag(out int k);if(f<1||f>5) { r.Skip(k);continue; }r.Need(k,f==5?5:0);
                switch(f) { case 1:c.Controller=r.UInt32();break;case 2:c.Slot=r.UInt32();break;case 3:c.Connected=r.Flag();break;
                    case 4:c.SampleAgeMs=r.UInt32();break;case 5:c.SamplesPerSecond=r.Single();break; }
            }
            return c;
        }
        private static PhysicsStatus Status(Reader r)
        {
            var s=new PhysicsStatus();var controllers=new List<PhysicsControllerStatus>();
            while(r.More)
            {
                int f=r.Tag(out int k);if(f<1||f>12) { r.Skip(k);continue; }r.Need(k,f==5?2:0);
                switch(f)
                {
                    case 1:s.PiSession=r.UInt();break;case 2:s.PiTimeUs=r.UInt();break;case 3:s.CameraConnected=r.Flag();break;
                    case 4:s.CameraAgeMs=r.UInt32();break;
                    case 5:if(controllers.Count>=4)throw new FormatException("Too many controllers.");controllers.Add(Controller(r.Message()));break;
                    case 6:s.InputsSent=r.UInt();break;case 7:s.ResultsAccepted=r.UInt();break;case 8:s.Timeouts=r.UInt();break;
                    case 9:s.FeedbackRouted=r.UInt();break;case 10:s.InputsRejected=r.UInt();break;
                    case 11:s.ResultsRejected=r.UInt();break;case 12:s.RepliesSent=r.UInt();break;
                }
            }
            s.Controllers=controllers.ToArray();return s;
        }
        public static PhysicsEnvelope Decode(byte[] data)
        {
            if(data==null||data.Length==0||data.Length>MaximumDatagramBytes)throw new FormatException("Expected one UDP envelope of 1..1200 bytes.");
            var r=new Reader(data,0,data.Length);var e=new PhysicsEnvelope();uint major=0,minor=0;int bodies=0;
            while(r.More)
            {
                int f=r.Tag(out int k);
                if(f==1||f==2||f==3||f==4)
                { r.Need(k,0);if(f==1)major=r.UInt32();else if(f==2)minor=r.UInt32();else if(f==3)e.Session=r.UInt();else e.Sequence=r.UInt(); }
                else if(f==10||f==12)
                { r.Need(k,2);bodies++;if(f==10)e.Input=Input(r.Message());else e.Status=Status(r.Message()); }
                else if(f==11)throw new FormatException("Unity must receive racket_input/pi_status, not input_result.");
                else r.Skip(k);
            }
            if(major!=0||minor!=4||e.Session==0||e.Sequence==0||bodies!=1)throw new FormatException("Invalid physics 0.4 envelope: major="+major+
                ", minor="+minor+", session="+e.Session+", sequence="+e.Sequence+", bodies="+bodies+".");
            return e;
        }
        private sealed class Writer
        {
            private readonly MemoryStream data=new MemoryStream();
            private void Raw(ulong n) { while(n>=128) { data.WriteByte((byte)(n|128));n>>=7; }data.WriteByte((byte)n); }
            public void UInt(int field,ulong n)
            { if(n==0)return;if(n>MaximumInteger)throw new ArgumentOutOfRangeException(nameof(n));Raw((ulong)field<<3);Raw(n); }
            public void Message(int field,byte[] bytes) { Raw(((ulong)field<<3)|2);Raw((ulong)bytes.Length);data.Write(bytes,0,bytes.Length); }
            public byte[] Bytes => data.ToArray();
        }
        public static byte[] EncodeResult(PhysicsIdentity id,uint gesture,ulong unitySession,ulong sequence,ulong frame,
            PhysicsDisposition disposition,PhysicsServeDisposition serve=PhysicsServeDisposition.NotSupplied)
        {
            if(unitySession==0||sequence==0||frame==0||disposition==PhysicsDisposition.Unspecified||disposition==PhysicsDisposition.Hit||
                disposition==PhysicsDisposition.CompletedMiss)throw new ArgumentException("This preview endpoint returns no-contact or technical results, never authoritative hit/miss cues.");
            var identity=new Writer();identity.UInt(1,id.Run);identity.UInt(2,id.PiSession);identity.UInt(3,id.Controller);
            identity.UInt(4,id.Boot);identity.UInt(5,id.Request);identity.UInt(6,id.Sample);identity.UInt(7,id.Slot);
            identity.UInt(8,id.Association);identity.UInt(9,id.Calibration);
            var result=new Writer();result.Message(1,identity.Bytes);result.UInt(2,gesture);result.UInt(3,unitySession);
            result.UInt(4,frame);result.UInt(5,(uint)disposition);result.UInt(8,gesture==0?0:(uint)serve);
            var envelope=new Writer();envelope.UInt(2,4);envelope.UInt(3,unitySession);envelope.UInt(4,sequence);envelope.Message(11,result.Bytes);
            return envelope.Bytes;
        }
    }
}
