using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MotionTennis.Protocol.V04;
using NUnit.Framework;
using UnityEngine;
using static MotionTennis.Protocol.V04.ProtocolContract;

namespace MotionTennis.Presentation.Tests
{
    // User-run interoperability fixtures. The agent has not executed these tests.
    public sealed class PiUnityProtocolTests
    {
        [Test] public void ResumeReportsTheFirstUnmetGateWithoutBypassingFreshness()
        {
            ulong now=2001000; byte[] identity=Enumerable.Repeat((byte)1,16).ToArray();
            var bindings=new List<WireMessage>(); var controllers=new List<WireMessage>();
            for(ulong slot=1;slot<=4;slot++)
            {
                bindings.Add(Message("PlayerBinding","player_slot",slot,"controller_id",100+slot,"controller_session_id",identity,
                    "tracking_session_id",identity,"person_id",slot,"association_version",1UL,"calibration_id",1UL));
                controllers.Add(Message("ControllerHealth","controller_id",100+slot,"controller_session_id",identity,"link_state",3UL,
                    "calibration_id",1UL,"last_seen_pi_us",1000000UL,"health",Message("Heartbeat","association_version",1UL)));
            }
            var roster=Message("MatchSetup","roster_revision",1UL,"players",List(bindings));
            var status=Message("DeviceStatus","roster_revision",1UL,"ready_slot_mask",15UL,"controllers",List(controllers),
                "camera",Message("CameraHealth","state",3UL,"timing_valid",true,"tracking_session_id",identity,
                    "last_frame_received_pi_us",1000000UL,"person_ids",new List<object>{1UL,2UL,3UL,4UL}));
            var mapping=new UnityClockMapping();
            mapping.Install(Message("ClockMap","mapping_id",1UL,"unity_session_id",identity,"unity_clock_id",2UL,"unity_anchor_us",2000000UL,
                "pi_anchor_us",1000000UL,"rate",1.0,"uncertainty_us",10UL,"valid_until_pi_us",6000000UL),identity,2);
            string Check(bool data=true,ulong lastStatus=2000000)=>ResumeReadiness.Check(true,data,roster,status,mapping,now,2000000,lastStatus);
            Assert.That(Check(),Is.Empty);
            Assert.That(Check(false),Does.Contain("Data stream"));
            Assert.That(Check(lastStatus:1000000),Does.Contain("device-status snapshot"));
            status.Set("ready_slot_mask",7UL); Assert.That(Check(),Does.Contain("ready_slot_mask=7")); status.Set("ready_slot_mask",15UL);
            controllers[3].Set("calibration_id",2UL); Assert.That(Check(),Does.Contain("Controller 104: calibration")); controllers[3].Set("calibration_id",1UL);
            controllers[3].Set("last_seen_pi_us",1UL); Assert.That(Check(),Does.Contain("Controller 104: source age"));
        }
        [Test] public void AllThirteenPinnedPythonGoldenMessagesRoundTripByteExactlyInCSharp()
        {
            string path=Path.Combine(Application.dataPath,"../Tools/PiMock/contract/examples.json");
            var matches=Regex.Matches(File.ReadAllText(path),"\"framed_hex\"\\s*:\\s*\"([0-9a-f]+)\"");
            Assert.That(matches.Count,Is.EqualTo(13));
            foreach(Match match in matches)
            {
                var framed=WireCodec.HashBytes(match.Groups[1].Value);
                int length=(framed[0]<<24)|(framed[1]<<16)|(framed[2]<<8)|framed[3];
                Assert.That(length,Is.EqualTo(framed.Length-4));
                byte[] payload=framed.Skip(4).ToArray(); var decoded=WireCodec.Decode(payload);
                Assert.That(WireCodec.Encode(decoded),Is.EqualTo(payload),decoded.BodyName);
            }
        }
        [Test] public void UnknownFieldsDuplicatesAndNonShortestVarintsAreRejected()
        {
            var valid=Message("Heartbeat","heartbeat_seq",1UL,"state",4UL);
            Assert.Throws<FormatException>(()=>WireCodec.Decode(new byte[]{8,1,8,2},"Heartbeat"));
            Assert.Throws<FormatException>(()=>WireCodec.Decode(new byte[]{8,129,0},"Heartbeat"));
            Assert.Throws<FormatException>(()=>WireCodec.Decode(WireCodec.Encode(valid).Concat(new byte[]{0x98,6,1}).ToArray(),"Heartbeat"));
            Assert.Throws<FormatException>(()=>WireCodec.Encode(Message("Heartbeat","state",99UL)));
        }
        [Test] public void NumericDecodeStillRejectsInvalidEnumsBooleansAndOutOfProfileIntegers()
        {
            Assert.Throws<FormatException>(()=>WireCodec.Decode(new byte[]{16,99},"Heartbeat"));
            Assert.Throws<FormatException>(()=>WireCodec.Decode(new byte[]{32,2},"Heartbeat"));
            Assert.Throws<FormatException>(()=>WireCodec.Decode(new byte[]{8,128,128,128,128,128,128,128,128,1},"Heartbeat"));
            Assert.That(WireCodec.Decode(WireCodec.Encode(Message("Heartbeat","heartbeat_seq",WireCodec.MaximumUint64)),"Heartbeat").U("heartbeat_seq"),Is.EqualTo(WireCodec.MaximumUint64));
        }
        [Test] public void LargeClockAnchorsKeepIntegerMicrosecondDifferences()
        {
            byte[] session=Guid.NewGuid().ToByteArray(); ulong anchor=(1UL<<55)+1, pi=anchor+123;
            var map=new UnityClockMapping();
            map.Install(Message("ClockMap","mapping_id",1UL,"unity_session_id",session,"unity_clock_id",2UL,
                "unity_anchor_us",anchor,"pi_anchor_us",pi,"rate",1.0,"uncertainty_us",1UL,"valid_until_pi_us",pi+5000000),session,2);
            Assert.That(map.TryMap(anchor+1,out ulong result,out var uncertainty),Is.True);
            Assert.That(result,Is.EqualTo(pi+1)); Assert.That(uncertainty,Is.LessThan(2));
            Assert.That(map.TryMap(anchor+5000001,out _,out _),Is.False);
        }
        [Test] public void TransportDiagnosticCannotInventAHitOrCueFromAValidPoseOrOverhead()
        {
            var evaluator=new NoBallDiagnosticEvaluator();
            var input=Message("RacketInput","transaction",Message("Transaction","controller_id",101UL,"controller_session_id",new byte[16],"request_seq",1UL),
                "sample_id",1UL,"player_slot",1UL,"serve",Message("ServeGesture","kind",2UL,"gesture_id",1UL,"observed_pi_us",100UL));
            var result=evaluator.Evaluate(input,1,200,1);
            Assert.That(result.U("disposition"),Is.EqualTo(1)); Assert.That(result.M("contact"),Is.Null);
            Assert.That(result.M("cue"),Is.Not.Null); Assert.That(result.M("cue").U("kind"),Is.Zero);
            Assert.That(result.U("serve_disposition"),Is.EqualTo(3));
            Assert.That(evaluator.Evaluate(input,2,300,1).U("serve_disposition"),Is.EqualTo(6));
        }
    }
}
