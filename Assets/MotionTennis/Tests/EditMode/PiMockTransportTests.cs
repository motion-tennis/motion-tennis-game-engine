using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using MotionTennis.Protocol.V04;
using NUnit.Framework;
using static MotionTennis.Protocol.V04.ProtocolContract;

namespace MotionTennis.Presentation.Tests
{
    // User-run real-loopback regression tests. Not executed by the agent.
    public sealed class PiMockTransportTests
    {
        [Test] public void FailedDataBindIdentifiesItsPortAndReleasesTheAlreadyOpenedControlListener()
        {
            var controlProbe=new TcpListener(IPAddress.Loopback,0);controlProbe.Start();
            int controlPort=((IPEndPoint)controlProbe.LocalEndpoint).Port;
            var occupied=new TcpListener(IPAddress.Loopback,0);occupied.Start();
            int dataPort=((IPEndPoint)occupied.LocalEndpoint).Port;
            controlProbe.Stop();
            try
            {
                using(var server=new PiUnityServer(Guid.NewGuid().ToByteArray(),controlPort,dataPort))
                {
                    Assert.Throws<SocketException>(()=>server.Start());
                    Assert.That(server.Running,Is.False);
                    Assert.That(server.BindingStage,Does.Contain("data TCP 127.0.0.1:"+dataPort));
                    controlProbe=new TcpListener(IPAddress.Loopback,controlPort);controlProbe.Start();
                    Assert.That(((IPEndPoint)controlProbe.LocalEndpoint).Port,Is.EqualTo(controlPort));
                }
            }
            finally { controlProbe.Stop();occupied.Stop(); }
        }
        [Test] public void DiagnosticTicksContinueWithoutUnityCallbacksAndStopBeforeDisposeReturns()
        {
            // Deliberately never call Update/FixedUpdate/Maintain/EvaluateTick from this thread.
            // Port zero reserves temporary loopback ports; no Python or scene is involved.
            using(var server=new PiUnityServer(Guid.NewGuid().ToByteArray(),0,0,timingWarningsOnly:true))
            using(var loop=new DiagnosticExchangeLoop(server))
            {
                server.Start(); loop.Start();
                Assert.That(SpinWait.SpinUntil(()=>loop.Steps>=10||loop.Failure.Length>0,1000),Is.True);
                Assert.That(loop.Failure,Is.Empty,loop.Diagnostics);
                ulong before=server.EvaluationTicks;
                Thread.Sleep(40); // Simulate a main-thread frame gap with no Unity callbacks.
                Assert.That(server.EvaluationTicks,Is.GreaterThan(before));
                Assert.That(loop.Failure,Is.Empty,loop.Diagnostics);
                loop.Dispose();
                ulong stopped=server.EvaluationTicks;
                Thread.Sleep(15);
                Assert.That(server.EvaluationTicks,Is.EqualTo(stopped));
                Assert.That(loop.Failure,Is.Empty,loop.Diagnostics);
            }
        }
        private static byte[] Frame(ulong seq)
        {
            var message=Message("Envelope","minor",4UL,"sender_id",100UL,"sender_session_id",new byte[16],"message_seq",seq,
                "sent_time_us",NativeClock.NowUs,"clock_id",1UL,"run_id",new byte[16],"hello",Message("Hello","role",1UL,
                    "schema_sha256",SchemaHash,"profile_sha256",ProfileHash,"input_hz",200UL,"data_port",41010UL));
            byte[] body=WireCodec.Encode(message); int n=body.Length; var packet=new byte[n+4];
            packet[0]=(byte)(n>>24);packet[1]=(byte)(n>>16);packet[2]=(byte)(n>>8);packet[3]=(byte)n;Array.Copy(body,0,packet,4,n);return packet;
        }
        [Test] public void LatePartialDataFrameWarnsAndCompletesWithoutLosingTheFollowingFrame()
        {
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var client=new TcpClient();
            FramedConnection connection=null;var warning=new ManualResetEventSlim();var delivered=new ManualResetEventSlim();
            var sequences=new List<ulong>();string closed="";
            try
            {
                client.Connect(IPAddress.Loopback,((IPEndPoint)listener.LocalEndpoint).Port);
                connection=new FramedConnection(listener.AcceptTcpClient(),LinkChannel.Data,(c,e,t)=>
                {
                    sequences.Add(e.U("message_seq"));if(sequences.Count==2)delivered.Set();
                },(c,reason)=>closed=reason,e=>e,timingWarningsOnly:true,onTimingWarning:reason=>warning.Set());
                connection.Start();var first=Frame(1);var second=Frame(2);
                client.GetStream().Write(first,0,1);
                Assert.That(warning.Wait(1000),Is.True,"A stalled partial prefix should warn after 50 ms.");
                Assert.That(connection.Closed,Is.False,closed);
                using(var joined=new MemoryStream())
                {
                    joined.Write(first,1,first.Length-1);joined.Write(second,0,second.Length);
                    var remaining=joined.ToArray();client.GetStream().Write(remaining,0,remaining.Length);
                }
                Assert.That(delivered.Wait(1000),Is.True,closed);
                Assert.That(sequences,Is.EqualTo(new ulong[]{1,2}));
                Assert.That(connection.Closed,Is.False,closed);
            }
            finally { connection?.Dispose();client.Close();listener.Stop();warning.Dispose();delivered.Dispose(); }
        }
        [Test] public void StrictModeStillExpiresAnIncompleteDataFrame()
        {
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var client=new TcpClient();
            FramedConnection connection=null;var lost=new ManualResetEventSlim();string reason="";
            try
            {
                client.Connect(IPAddress.Loopback,((IPEndPoint)listener.LocalEndpoint).Port);
                connection=new FramedConnection(listener.AcceptTcpClient(),LinkChannel.Data,(c,e,t)=>{},
                    (c,why)=>{reason=why;lost.Set();},e=>e);connection.Start();
                client.GetStream().Write(new byte[]{0},0,1);
                Assert.That(lost.Wait(1000),Is.True);
                Assert.That(reason,Does.Contain("Partial frame assembly expired"));
                Assert.That(connection.TransportInterrupted,Is.False,"Strict expiry remains an error, not an ordinary disconnect.");
            }
            finally { connection?.Dispose();client.Close();listener.Stop();lost.Dispose(); }
        }
        [Test] public void ReceiveBackpressureWaitsForCapacityWithoutDroppingTheNextFrame()
        {
            var listener=new TcpListener(IPAddress.Loopback,0); listener.Start(); var client=new TcpClient();
            FramedConnection connection=null; var first=new ManualResetEventSlim(); var second=new ManualResetEventSlim();
            int allowed=1,count=0; string closed="";
            try
            {
                client.Connect(IPAddress.Loopback,((IPEndPoint)listener.LocalEndpoint).Port);
                var accepted=listener.AcceptTcpClient();
                connection=new FramedConnection(accepted,LinkChannel.Data,(c,e,t)=>
                {
                    int number=Interlocked.Increment(ref count);
                    if(number==1) { Volatile.Write(ref allowed,0); first.Set(); } else second.Set();
                },(c,reason)=>closed=reason,e=>e,c=>Volatile.Read(ref allowed)==1);
                connection.Attached=true; connection.Start();
                using(var joined=new MemoryStream())
                {
                    var a=Frame(1);var b=Frame(2);joined.Write(a,0,a.Length);joined.Write(b,0,b.Length);
                    byte[] bytes=joined.ToArray();client.GetStream().Write(bytes,0,bytes.Length);
                }
                Assert.That(first.Wait(1000),Is.True);
                Thread.Sleep(5);Assert.That(Volatile.Read(ref count),Is.EqualTo(1));
                Volatile.Write(ref allowed,1);
                Assert.That(second.Wait(1000),Is.True);Assert.That(Volatile.Read(ref count),Is.EqualTo(2));
                Assert.That(connection.Closed,Is.False,closed);
            }
            finally { connection?.Dispose();client.Close();listener.Stop();first.Dispose();second.Dispose(); }
        }
        [Test] public void MalformedFrameReportsTheReceiveExceptionInsteadOfOnlyAnEventualSocketReset()
        {
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var client=new TcpClient();
            FramedConnection connection=null;var lost=new ManualResetEventSlim();string reason="";
            try
            {
                client.Connect(IPAddress.Loopback,((IPEndPoint)listener.LocalEndpoint).Port);
                connection=new FramedConnection(listener.AcceptTcpClient(),LinkChannel.Data,(c,e,t)=>Assert.Fail("Invalid frame was delivered."),
                    (c,why)=>{reason=why;lost.Set();},e=>e);connection.Start();
                client.GetStream().Write(new byte[4],0,4);
                Assert.That(lost.Wait(1000),Is.True);Assert.That(reason,Does.Contain("Receive FormatException"));
                Assert.That(reason,Does.Contain("Invalid frame length"));
                Assert.That(connection.TransportInterrupted,Is.False);
            }
            finally { connection?.Dispose();client.Close();listener.Stop();lost.Dispose(); }
        }
        [Test] public void PeerShutdownIsARecoverableInterruptionRatherThanAProtocolFailure()
        {
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var client=new TcpClient();
            FramedConnection connection=null;var lost=new ManualResetEventSlim();string reason="";
            try
            {
                client.Connect(IPAddress.Loopback,((IPEndPoint)listener.LocalEndpoint).Port);
                connection=new FramedConnection(listener.AcceptTcpClient(),LinkChannel.Data,(c,e,t)=>{},
                    (c,why)=>{reason=why;lost.Set();},e=>e);connection.Start();client.Close();
                Assert.That(lost.Wait(1000),Is.True);Assert.That(connection.TransportInterrupted,Is.True,reason);
            }
            finally { connection?.Dispose();client.Close();listener.Stop();lost.Dispose(); }
        }
    }
}
