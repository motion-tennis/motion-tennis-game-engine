using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using MotionTennis.PhysicsUdp;
using NUnit.Framework;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    // Authored for the user. No socket, PlayMode scene or real packet interception.
    public sealed class UdpPacketCaptureTests
    {
        [Serializable] private sealed class JsonReport
        {
            public string format;
            public long rx_datagrams;
            public JsonPacket[] packets;
        }
        [Serializable] private sealed class JsonPacket
        {
            public string peer_address,detail,hex;
            public int peer_port,datagram_bytes,captured_bytes;
        }
        [Test] public void RareRejectedPacketSurvivesFirstAndTailRetentionAndAllPacketsAreCounted()
        {
            var capture=new UdpPacketCapture();capture.Start(60);
            var peer=new IPEndPoint(IPAddress.Parse("192.168.50.127"),39876);
            for(int i=0;i<1000;i++)capture.Record("RX",peer,new byte[]{123,34},
                new PacketDecision(i==400?"peer_rejected":"queued_input",i==400?"Expected source port 41051.":""));
            capture.Stop();var report=capture.Snapshot();
            Assert.That(report.Rx,Is.EqualTo(1000));Assert.That(report.Packets.Length,Is.LessThanOrEqualTo(512));
            var rare=report.Packets.Single(p=>p.Outcome=="peer_rejected");
            Assert.That(rare.PeerPort,Is.EqualTo(39876));Assert.That(rare.Hex,Is.EqualTo("7b22"));
            Assert.That(report.Outcomes.Single(p=>p.Key=="RX/peer_rejected").Value,Is.EqualTo(1));
            Assert.That(report.Active,Is.False);
        }
        [Test] public void ExportIsParseableJsonPreservesEscapeCharactersAndDeclaresOversizeTruncation()
        {
            var capture=new UdpPacketCapture();capture.Start();
            var bytes=Enumerable.Repeat((byte)255,3000).ToArray();
            string detail="unexpected \"wire\"\npath\\value\t\u0001";
            capture.Record("RX",new IPEndPoint(IPAddress.Loopback,41051),bytes,new PacketDecision("decode_error",detail));
            capture.Stop();string path=Path.Combine(Path.GetTempPath(),"motion-udp-capture-test-"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                UdpPacketCapture.WriteJson(path,capture.Snapshot(),new Dictionary<string,string>{{"expected_pi","127.0.0.1:41051"}});
                var json=JsonUtility.FromJson<JsonReport>(File.ReadAllText(path));
                Assert.That(json.format,Is.EqualTo("motion-tennis-udp-capture-v1"));Assert.That(json.rx_datagrams,Is.EqualTo(1));
                var packet=json.packets.Single();Assert.That(packet.detail,Is.EqualTo(detail));
                Assert.That(packet.peer_port,Is.EqualTo(41051));Assert.That(packet.datagram_bytes,Is.EqualTo(3000));
                Assert.That(packet.captured_bytes,Is.EqualTo(2048));Assert.That(packet.hex.Length,Is.EqualTo(4096));
            }
            finally { if(File.Exists(path))File.Delete(path); }
        }
    }
}
