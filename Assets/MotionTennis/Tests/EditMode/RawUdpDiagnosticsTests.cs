using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using MotionTennis.PhysicsUdp;
using NUnit.Framework;

namespace MotionTennis.Presentation.Tests
{
    // User-run loopback integration only. The agent has not opened sockets or run this test.
    public sealed class RawUdpDiagnosticsTests
    {
        [Test] public void ProtobufMessagesAndAcksRemainVisibleAfterFileCaptureStopsAndHalloDoesNotReplaceLastAck()
        {
            using(var pi=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            {
                int port=((IPEndPoint)pi.Client.LocalEndPoint).Port;pi.Client.ReceiveTimeout=3000;
                using(var endpoint=new PhysicsUdpEndpoint("127.0.0.1",0,"127.0.0.1",port))
                {
                    endpoint.Start();endpoint.PacketCapture.Start();endpoint.PacketCapture.Stop();
                    const string hex="10041801200152230a12080110011801200128013001380140014801180120015205250000803f58017802";
                    byte[] input=Enumerable.Range(0,hex.Length/2).Select(i=>Convert.ToByte(hex.Substring(i*2,2),16)).ToArray();
                    var target=new IPEndPoint(IPAddress.Loopback,endpoint.BoundInputPort);
                    pi.Send(input,input.Length,target);
                    Assert.That(SpinWait.SpinUntil(()=>endpoint.CaptureRaw().Received==1,3000),Is.True);
                    endpoint.PumpFrame(17);IPEndPoint from=new IPEndPoint(IPAddress.Any,0);
                    byte[] response=pi.Receive(ref from);
                    Assert.That(SpinWait.SpinUntil(()=>endpoint.CaptureRaw().ProtobufAcksSent==1,3000),Is.True);
                    var traffic=endpoint.CaptureRaw();
                    Assert.That(traffic.LastDecoded,Does.Contain("racket_input"));Assert.That(traffic.LastDecoded,Does.Contain("controller=1"));
                    Assert.That(traffic.LastAckSummary,Does.Contain("Envelope.input_result"));Assert.That(traffic.LastAckSummary,Does.Contain("sample=1"));
                    Assert.That(traffic.LastAckBytes,Is.EqualTo(response.Length));Assert.That(traffic.LastAckPeer,Is.EqualTo("127.0.0.1:"+port));
                    Assert.That(endpoint.PacketCapture.Active,Is.False,"Live diagnostics must not require an active file capture.");
                    string ackHex=traffic.LastAckHex;
                    Assert.That(endpoint.RequestHello(),Is.True);
                    CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("Hallo"),pi.Receive(ref from));
                    Assert.That(SpinWait.SpinUntil(()=>endpoint.CaptureRaw().HellosSent==1,3000),Is.True);
                    Assert.That(endpoint.CaptureRaw().LastAckHex,Is.EqualTo(ackHex),"A bootstrap greeting must not overwrite the last Protobuf ACK display.");
                }
            }
        }
        [Test] public void RawModeSendsHalloAndAcksConfiguredPiEvenWhenDataArrivesFromAnotherSourcePort()
        {
            using(var pi=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            using(var otherSender=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            {
                int piPort=((IPEndPoint)pi.Client.LocalEndPoint).Port;
                pi.Client.ReceiveTimeout=3000;otherSender.Client.ReceiveTimeout=3000;
                using(var endpoint=new PhysicsUdpEndpoint("127.0.0.1",0,"127.0.0.1",piPort,true))
                {
                    endpoint.PacketCapture.Start();endpoint.Start();
                    var target=new IPEndPoint(IPAddress.Loopback,endpoint.BoundInputPort);
                    Assert.That(endpoint.RequestHello(),Is.True);
                    IPEndPoint from=new IPEndPoint(IPAddress.Any,0);
                    CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("Hallo"),pi.Receive(ref from));
                    Assert.That(from.Port,Is.EqualTo(endpoint.BoundInputPort));
                    Assert.That(((IPEndPoint)otherSender.Client.LocalEndPoint).Port,Is.Not.EqualTo(piPort));
                    var payloads=new[]
                    {
                        Encoding.UTF8.GetBytes("plain text"),Encoding.UTF8.GetBytes("{\"unrelated\":123}"),
                        new byte[]{0,255,1},Array.Empty<byte>(),Enumerable.Repeat((byte)255,2048).ToArray()
                    };
                    foreach(var payload in payloads)
                    {
                        otherSender.Send(payload,payload.Length,target);
                        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("ACK"),pi.Receive(ref from));
                        Assert.That(from.Port,Is.EqualTo(endpoint.BoundInputPort));
                    }
                    var ack=Encoding.UTF8.GetBytes("ACK");otherSender.Send(ack,ack.Length,target);
                    Assert.That(SpinWait.SpinUntil(()=>endpoint.CaptureRaw().AcksReceived==1,3000),Is.True);
                    Assert.That(pi.Client.Poll(100000,SelectMode.SelectRead),Is.False,"ACK must not start an ACK echo loop.");
                    Assert.That(otherSender.Client.Poll(100000,SelectMode.SelectRead),Is.False,"Replies must target the configured Pi receiver, not the incoming source port.");
                    var raw=endpoint.CaptureRaw();Assert.That(raw.Received,Is.EqualTo(6));Assert.That(raw.AcksSent,Is.EqualTo(5));
                    Assert.That(raw.HellosSent,Is.EqualTo(1));Assert.That(endpoint.Capture().Received,Is.Zero);
                    for(int i=0;i<4;i++)Assert.That(endpoint.Capture().ForSlot(i).Input,Is.Null,"Raw data cannot fabricate a player identity.");
                    endpoint.PacketCapture.Stop();var report=endpoint.PacketCapture.Snapshot();
                    Assert.That(report.Rx,Is.EqualTo(6));Assert.That(report.Tx,Is.EqualTo(6));
                    Assert.That(report.Packets.Any(p=>p.Outcome=="raw_received"&&p.DatagramBytes==2048),Is.True);
                }
            }
        }
    }
}
