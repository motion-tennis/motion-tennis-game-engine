using System;
using System.Collections.Generic;
using System.Reflection;
using MotionTennis.PhysicsUdp;
using NUnit.Framework;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    // User-run only. Companion Python tests encode the same vectors with official protobuf.
    // No sockets, running Unity scene or hardware are required by these EditMode checks.
    public sealed class PhysicsUdpTests
    {
        private const string InputHex="10041801200152230a12080110011801200128013001380140014801180120015205250000803f58017802";
        private const string ResultHex="1004180120015a1a0a12080110011801200128013001380140014801180120012801";
        private static byte[] Hex(string s)
        { byte[] bytes=new byte[s.Length/2];for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(s.Substring(i*2,2),16);return bytes; }
        [Test] public void RecordedRealPiPacketHasUsableImuOnlyPoseAndCompleteReplyIdentity()
        {
            // Actual RX evidence: pi-udp-20261217-133242-368.json, controller 2 / slot A2.
            const string actual="100418baeeaa8bebb5d23e20eab11752530a24080110baeeaa8bebb5d23e180220d2efd684b3be9876289efd0b309efd0b38024001480110d5d1919b2b18c3a181bd1420d0a181bd143a00520a1d25a5c93d2590c17e3f580162051d87d7c9bd6a007802";
            var input=PhysicsCodec.Decode(Hex(actual)).Input;
            Assert.That(input.Valid,Is.True);Assert.That(input.Identity.Controller,Is.EqualTo(2));
            Assert.That(input.Identity.Slot,Is.EqualTo(2));Assert.That(input.Identity.Sample,Is.EqualTo(196254));
            Assert.That(input.Identity.Association,Is.EqualTo(1));Assert.That(input.Identity.Calibration,Is.EqualTo(1));
            Assert.That(input.Quality,Is.EqualTo(2));Assert.That(input.PositionValid,Is.False);Assert.That(input.OrientationValid,Is.True);
            Assert.That(input.Identity.PiSession,Is.EqualTo(35265386738530106UL));
            // Same identity as the real Pi packet; no hit/cue is invented for the ACK.
            var result=PhysicsCodec.EncodeResult(input.Identity,0,1,1,7,PhysicsDisposition.AppliedNoContact);
            const string expected="1004180120015a2c0a24080110baeeaa8bebb5d23e180220d2efd684b3be9876289efd0b309efd0b380240014801180120072801";
            CollectionAssert.AreEqual(Hex(expected),result);
        }
        [Test] public void PhysicsWireUsesNumericIdentityAndAcceptsImuOnlyInput()
        {
            var e=PhysicsCodec.Decode(Hex(InputHex));var input=e.Input;
            Assert.That(e.Session,Is.EqualTo(1));Assert.That(input.Identity.Controller,Is.EqualTo(1));
            Assert.That(input.Valid,Is.True);Assert.That(input.Quality,Is.EqualTo(2));
            Assert.That(input.PositionValid,Is.False);Assert.That(input.Orientation.W,Is.EqualTo(1));
            Assert.That(input.CapturePiUs,Is.EqualTo(1));
        }
        [Test] public void NoContactResultEchoesAllNineIdentityFieldsWithoutCueOrContact()
        {
            var bytes=PhysicsCodec.EncodeResult(new PhysicsIdentity(1,1,1,1,1,1,1,1,1),0,1,1,1,PhysicsDisposition.AppliedNoContact);
            CollectionAssert.AreEqual(Hex(ResultHex),bytes);
            Assert.Throws<ArgumentException>(()=>PhysicsCodec.EncodeResult(new PhysicsIdentity(),0,1,1,1,PhysicsDisposition.Hit));
        }
        [Test] public void MalformedWrongDirectionAndOldTcpBytesDoNotBecomePoses()
        {
            var truncated=Hex(InputHex);Array.Resize(ref truncated,truncated.Length-1);
            Assert.Throws<FormatException>(()=>PhysicsCodec.Decode(truncated));
            Assert.Throws<FormatException>(()=>PhysicsCodec.Decode(Hex(ResultHex)));
            Assert.Throws<FormatException>(()=>PhysicsCodec.Decode(new byte[1201]));
            Assert.Throws<FormatException>(()=>PhysicsCodec.Decode(new byte[]{0,0,0,12,16,4}));
        }
        [Test] public void DuplicateInputIsNotAppliedOrAnsweredTwiceAndFramePumpDoesNotErasePose()
        {
            using(var endpoint=new PhysicsUdpEndpoint())
            {
                var receive=typeof(PhysicsUdpEndpoint).GetMethod("Receive",BindingFlags.Instance|BindingFlags.NonPublic);
                receive.Invoke(endpoint,new object[]{Hex(InputHex)});receive.Invoke(endpoint,new object[]{Hex(InputHex)});
                var before=endpoint.Capture();Assert.That(before.Duplicates,Is.EqualTo(1));
                endpoint.PumpFrame(7);var after=endpoint.Capture();
                Assert.That(after.ForSlot(0).Input,Is.SameAs(before.ForSlot(0).Input));
                Assert.That(after.ForSlot(0).Input.Identity.Sample,Is.EqualTo(1));
            }
        }
        [Test] public void DelayedPacketFromRetiredControllerBootCannotReplaceTheNewPose()
        {
            using(var endpoint=new PhysicsUdpEndpoint())
            {
                var receive=typeof(PhysicsUdpEndpoint).GetMethod("Receive",BindingFlags.Instance|BindingFlags.NonPublic);
                var changedBoot=InputHex.Replace("180120012801","180120022801");
                receive.Invoke(endpoint,new object[]{Hex(InputHex)});
                receive.Invoke(endpoint,new object[]{Hex(changedBoot)});
                receive.Invoke(endpoint,new object[]{Hex(InputHex)});
                Assert.That(endpoint.Capture().ForSlot(0).Input.Identity.Boot,Is.EqualTo(2));
                Assert.That(endpoint.Capture().Duplicates,Is.EqualTo(1));
            }
        }
        [Test] public void SourceSwitchClearsConfirmationEvenIfTheSameControllerKeepsSending()
        {
            var root=new GameObject("Source switch test");root.SetActive(false);
            try
            {
                var exchange=root.AddComponent<PiMockExchange>();
                var adapter=root.AddComponent<PiMockLobbyAdapter>();adapter.Configure(exchange,null);
                using(var endpoint=new PhysicsUdpEndpoint())
                {
                    // Inject a packet without starting a socket or the Unity play loop.
                    typeof(PhysicsUdpEndpoint).GetMethod("Receive",BindingFlags.Instance|BindingFlags.NonPublic)
                        .Invoke(endpoint,new object[]{Hex(InputHex)});
                    typeof(PiMockExchange).GetProperty(nameof(PiMockExchange.Frame)).GetSetMethod(true)
                        .Invoke(exchange,new object[]{endpoint.Capture()});
                    adapter.TryGetSnapshot(out var initial);
                    Assert.That(adapter.Submit(new LobbyCommand(LobbyCommandKind.ReserveCandidate,PlayerSlot.A1,
                        initial.Revision,candidateControllerId:1),out var reason),Is.True,reason);
                    adapter.TryGetSnapshot(out var reserved);
                    var token=reserved.At(PlayerSlot.A1).BindingToken;
                    Assert.That(adapter.Submit(new LobbyCommand(LobbyCommandKind.Confirm,PlayerSlot.A1,
                        reserved.Revision,token),out reason),Is.True,reason);
                    adapter.TryGetSnapshot(out var confirmed);
                    Assert.That(confirmed.At(PlayerSlot.A1).Confirmed,Is.True);
                    adapter.ResetSourceBindings();
                    adapter.TryGetSnapshot(out var switched);
                    Assert.That(switched.Revision,Is.GreaterThan(confirmed.Revision));
                    Assert.That(switched.At(PlayerSlot.A1).Occupied,Is.False);
                    Assert.That(switched.At(PlayerSlot.A1).Confirmed,Is.False);
                    Assert.That(adapter.CanContinueMatch,Is.False);
                    Assert.That(adapter.Submit(new LobbyCommand(LobbyCommandKind.Confirm,PlayerSlot.A1,
                        switched.Revision,token),out reason),Is.False,"Old confirmation must not authorize the selected source.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        [Test] public void LocalUdpReadinessDoesNotForgeHardwareBarriers()
        {
            var slots=new List<LobbySlot>();
            for(uint i=1;i<=4;i++)
                slots.Add(new LobbySlot((PlayerSlot)i,"UDP",input:LobbyInput.PhysicsPreview,stage:LobbyStage.Ready,
                    identity:new LobbyCandidate("Reported",i,Guid.NewGuid(),Guid.NewGuid(),i),bindingToken:Guid.NewGuid(),
                    associationVersion:1,calibrationId:1,confirmed:true,localPreviewEvidence:true));
            var snapshot=new LobbySnapshot(1,slots,Array.Empty<LobbyCandidate>(),true,"Local only");
            Assert.That(LobbyReadiness.FirstUnmet(snapshot,false),Is.Empty);
            Assert.That(LobbyReadiness.FirstUnmet(snapshot,true),Is.Not.Empty);
            foreach(var slot in slots) { Assert.That(slot.HasValidBarriers,Is.False);Assert.That(slot.ClockValid,Is.False); }
        }
        [Test] public void SensorXBecomesShaftAndRhForwardBecomesUnityForwardAtEitherCourtEnd()
        {
            var rotation=PhysicsPoseAdapter.SensorToPose(Quaternion.identity,Vector3.right,Vector3.forward);
            Assert.That(Vector3.Distance(rotation*Vector3.up,Vector3.right),Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(rotation*Vector3.back,Vector3.back),Is.LessThan(.0001f));
            foreach(float yaw in new[]{0f,180f})
            {
                var body=Quaternion.Euler(0,yaw,0);
                Assert.That(Vector3.Distance(body*rotation*Vector3.up,body*Vector3.right),Is.LessThan(.0001f));
            }
            Assert.Throws<ArgumentException>(()=>PhysicsPoseAdapter.SensorToPose(Quaternion.identity,Vector3.up,Vector3.up));
        }
    }
}
