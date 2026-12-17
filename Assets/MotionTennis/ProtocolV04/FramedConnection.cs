using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace MotionTennis.Protocol.V04
{
    // Blocking socket operations live exclusively on worker tasks. Bounded queues never block Unity.
    public sealed class FramedConnection : IDisposable
    {
        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly BlockingCollection<WireMessage> outgoing;
        private readonly Action<FramedConnection,WireMessage,ulong> receive;
        private readonly Action<FramedConnection,string> lost;
        private readonly Func<WireMessage,WireMessage> stamp;
        private readonly Func<FramedConnection,bool> receiveCapacity;
        private readonly object sendSync=new object();
        private readonly int maximumOutgoing;
        private readonly bool warnOnDataTiming;
        private readonly Action<string> timingWarning;
        private struct FrameBudget { internal ulong Deadline; internal bool Warned; }
        private int outstandingFrames;
        private int closed;
        public readonly LinkChannel Channel;
        public bool Attached;
        public readonly ulong OpenedUs=NativeClock.NowUs;
        public bool Closed => Volatile.Read(ref closed)!=0;
        public bool TransportInterrupted { get; private set; }
        // Includes a frame currently being written, not just items left in the collection.
        public int Queued => Volatile.Read(ref outstandingFrames);
        public FramedConnection(TcpClient socket,LinkChannel channel,Action<FramedConnection,WireMessage,ulong> onReceive,
            Action<FramedConnection,string> onLost,Func<WireMessage,WireMessage> stampAtSend,
            Func<FramedConnection,bool> canReceive=null,bool timingWarningsOnly=false,Action<string> onTimingWarning=null)
        {
            client=socket; Channel=channel; receive=onReceive; lost=onLost; stamp=stampAtSend; receiveCapacity=canReceive;
            warnOnDataTiming=timingWarningsOnly&&channel==LinkChannel.Data; timingWarning=onTimingWarning;
            client.NoDelay=true; stream=client.GetStream(); stream.ReadTimeout=250;
            // Diagnostic tolerance keeps ONE in-flight write alive, without resending bytes.
            // Closing the socket still interrupts it; queue and payload bounds stay unchanged.
            stream.WriteTimeout=warnOnDataTiming?Timeout.Infinite:channel==LinkChannel.Data?50:1000;
            maximumOutgoing=channel==LinkChannel.Data?4:16;
            outgoing=new BlockingCollection<WireMessage>(maximumOutgoing);
        }
        public void Start() { _=Task.Run(ReadLoop); _=Task.Run(WriteLoop); }
        public bool TrySend(WireMessage message)
        {
            lock(sendSync)
            {
                if(Closed||Queued>=maximumOutgoing)return false;
                Interlocked.Increment(ref outstandingFrames);
                try { if(outgoing.TryAdd(message))return true; }
                catch(InvalidOperationException) { }
                Interlocked.Decrement(ref outstandingFrames); return false;
            }
        }
        private void WaitForReceiveCapacity()
        {
            if(Channel!=LinkChannel.Data||!Attached||receiveCapacity==null)return;
            ulong deadline=NativeClock.NowUs+50000;
            bool warned=false;
            while(!Closed&&!receiveCapacity(this))
            {
                if(NativeClock.NowUs>=deadline)
                {
                    if(!warnOnDataTiming)throw new IOException("Data ingress remained full for 50 ms; receive backpressure expired.");
                    if(!warned) { warned=true; timingWarning?.Invoke("Data ingress has waited over 50 ms; continuing bounded backpressure."); }
                }
                // Only this I/O worker waits. Unity never waits for a socket or queue slot.
                Thread.Sleep(1);
            }
        }
        private ulong CheckBudget(ref FrameBudget budget)
        {
            ulong now=NativeClock.NowUs;
            if(budget.Deadline>0&&now>=budget.Deadline)
            {
                if(!warnOnDataTiming)throw new IOException("Partial frame assembly expired.");
                if(!budget.Warned)
                {
                    budget.Warned=true;
                    timingWarning?.Invoke("Data frame assembly exceeded 50 ms; continuing the same frame without resynchronizing.");
                }
            }
            return now;
        }
        private int Byte(ref FrameBudget budget)
        {
            while(!Closed)
            {
                ulong now=CheckBudget(ref budget);
                stream.ReadTimeout=budget.Deadline==0||budget.Warned?250:(int)Math.Max(1,Math.Min(250,(budget.Deadline-now)/1000+1));
                try { int value=stream.ReadByte(); if(value<0)throw new EndOfStreamException("Remote socket closed."); return value; }
                catch(IOException e) when(e.InnerException is SocketException se&&(se.SocketErrorCode==SocketError.TimedOut||se.SocketErrorCode==SocketError.WouldBlock)) { }
            }
            throw new ObjectDisposedException(nameof(FramedConnection));
        }
        private void ReadLoop()
        {
            try
            {
                while(!Closed)
                {
                    // Leave the next frame in TCP until an application slot exists. This keeps
                    // the four-frame ingress bound without dropping samples or reading a fifth.
                    WaitForReceiveCapacity();
                    var budget=new FrameBudget();
                    uint length=(uint)Byte(ref budget)<<24; budget.Deadline=NativeClock.NowUs+(Channel==LinkChannel.Data?50000UL:1000000UL);
                    length|=(uint)Byte(ref budget)<<16; length|=(uint)Byte(ref budget)<<8; length|=(uint)Byte(ref budget);
                    if(length==0||length>8192)throw new FormatException("Invalid frame length; stream closed.");
                    var payload=new byte[(int)length]; ReadPayload(payload,ref budget);
                    ulong received=NativeClock.NowUs; var message=WireCodec.Decode(payload); receive(this,message,received);
                }
            }
            catch(Exception e) { CloseIoFailure("Receive",e); }
        }
        private void ReadPayload(byte[] payload,ref FrameBudget budget)
        {
            int offset=0;
            while(offset<payload.Length&&!Closed)
            {
                ulong now=CheckBudget(ref budget);
                stream.ReadTimeout=budget.Warned?250:(int)Math.Max(1,Math.Min(250,(budget.Deadline-now)/1000+1));
                try { int count=stream.Read(payload,offset,payload.Length-offset); if(count==0)throw new EndOfStreamException(); offset+=count; }
                catch(IOException e) when(e.InnerException is SocketException se&&(se.SocketErrorCode==SocketError.TimedOut||se.SocketErrorCode==SocketError.WouldBlock)) { }
            }
            if(offset!=payload.Length)throw new EndOfStreamException();
            CheckBudget(ref budget);
        }
        private void WriteLoop()
        {
            try
            {
                while(!Closed)
                {
                    if(!outgoing.TryTake(out var message,100))continue;
                    try
                    {
                        ulong now=NativeClock.NowUs;
                        if(Channel==LinkChannel.Data&&now-message.U("sent_time_us")>50000)
                        {
                            if(!warnOnDataTiming)throw new IOException("Queued data frame expired.");
                            timingWarning?.Invoke("Queued data frame exceeded 50 ms; sending its original correlated result.");
                        }
                        var payload=WireCodec.Encode(stamp(message)); int n=payload.Length;
                        var frame=new byte[n+4]; frame[0]=(byte)(n>>24); frame[1]=(byte)(n>>16); frame[2]=(byte)(n>>8); frame[3]=(byte)n; Array.Copy(payload,0,frame,4,n);
                        ulong started=NativeClock.NowUs; stream.Write(frame,0,frame.Length);
                        if(warnOnDataTiming&&NativeClock.NowUs-started>50000)timingWarning?.Invoke("Data socket write exceeded 50 ms; frame completed once.");
                    }
                    finally { Interlocked.Decrement(ref outstandingFrames); }
                }
            }
            catch(Exception e) { CloseIoFailure("Send",e); }
        }
        private void CloseIoFailure(string operation,Exception exception)
        {
            // A stopped process or broken socket is a recoverable connection loss. Framing,
            // codec, strict-deadline and protocol failures retain their error classification.
            var socket=exception as SocketException??exception.InnerException as SocketException;
            bool interrupted=exception is EndOfStreamException||socket!=null&&
                socket.SocketErrorCode!=SocketError.TimedOut&&socket.SocketErrorCode!=SocketError.WouldBlock;
            Close(operation+" "+exception.GetType().Name+": "+exception.Message,interrupted);
        }
        public void Close(string reason,bool transportInterrupted=false)
        {
            if(Interlocked.Exchange(ref closed,1)!=0)return;
            TransportInterrupted=transportInterrupted;
            outgoing.CompleteAdding(); client.Close(); lost(this,reason);
        }
        public void Dispose() => Close("Local shutdown.");
    }
}
