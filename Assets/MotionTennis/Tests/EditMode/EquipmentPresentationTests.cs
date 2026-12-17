using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    public sealed class EquipmentPresentationTests
    {
        private static PresentationFrame Frame(ulong batch, ContactEffectOrigin origin, bool practice, RuleEventKind? canonical = null,PlayerSlot? effectSlot=null)
        {
            var snapshot = MockMatchProvider.CreateFixture(MockFixture.Ready).Snapshot;
            var key = new VisualEventKey(snapshot.GameSessionId,1,batch,0);
            var events = canonical.HasValue ? new[] { new VisualEvent(key,canonical.Value,1,PlayerSlot.A1,null,false,0,0,1) } : Array.Empty<VisualEvent>();
            return new PresentationFrame(snapshot,1,batch,events,new HudProjection("Effect test",Array.Empty<SlotHudStatus>(),unscoredPractice:practice),
                new[] { new ContactEffectEvent(key,ContactEffectKind.RacketContact,origin,new WorldVector(1,1,2),effectSlot) });
        }
        [Test] public void RepeatedFrameAndTwoConsumersCannotDuplicateAContact()
        {
            var gate = new ContactEffectGate(); var frame = Frame(1,ContactEffectOrigin.LocalPreview,true);
            Assert.That(gate.TryAccept(frame,frame.ContactEffects[0],SessionMode.LocalPreview,false),Is.True);
            Assert.That(gate.TryAccept(frame,frame.ContactEffects[0],SessionMode.LocalPreview,false),Is.False);
            Assert.That(gate.AcceptedCount,Is.EqualTo(1));
        }
        [Test] public void OldIdentityIsNotReplayedAfterThousandsOfOtherContacts()
        {
            var gate = new ContactEffectGate(); var first = Frame(1,ContactEffectOrigin.LocalPreview,true);
            gate.TryAccept(first,first.ContactEffects[0],SessionMode.LocalPreview,false);
            for (ulong batch = 2; batch < 4100; batch++)
            { var next = Frame(batch,ContactEffectOrigin.LocalPreview,true); gate.TryAccept(next,next.ContactEffects[0],SessionMode.LocalPreview,false); }
            Assert.That(gate.TryAccept(first,first.ContactEffects[0],SessionMode.LocalPreview,false),Is.False);
        }
        [Test] public void PreviewOriginCannotDeclareAConnectedHit()
        {
            var frame = Frame(1,ContactEffectOrigin.LocalPreview,true,RuleEventKind.LegalContact);
            Assert.That(new ContactEffectGate().TryAccept(frame,frame.ContactEffects[0],SessionMode.ConnectedSession,true),Is.False);
        }
        [Test] public void OrdinaryFixtureCannotPretendToBeThePlayablePreview()
        {
            var frame = Frame(1,ContactEffectOrigin.LocalPreview,false);
            Assert.That(new ContactEffectGate().TryAccept(frame,frame.ContactEffects[0],SessionMode.LocalPreview,false),Is.False);
        }
        [TestCase(null,false)] [TestCase(RuleEventKind.PointAwarded,false)] [TestCase(RuleEventKind.LegalContact,true)]
        public void ConnectedEffectRequiresAnAcceptedMatchingCanonicalContact(RuleEventKind? canonical, bool expected)
        {
            var frame = Frame(1,ContactEffectOrigin.AcceptedCommit,false,canonical);
            Assert.That(new ContactEffectGate().TryAccept(frame,frame.ContactEffects[0],SessionMode.ConnectedSession,true),Is.EqualTo(expected));
            Assert.That(new ContactEffectGate().TryAccept(frame,frame.ContactEffects[0],SessionMode.ConnectedSession,false),Is.False);
        }
        [Test] public void ContactReactionSlotMustMatchTheAcceptedCanonicalHitter()
        {
            var correct=Frame(1,ContactEffectOrigin.AcceptedCommit,false,RuleEventKind.LegalContact,PlayerSlot.A1);
            Assert.That(new ContactEffectGate().TryAccept(correct,correct.ContactEffects[0],SessionMode.ConnectedSession,true),Is.True);
            var wrong=Frame(2,ContactEffectOrigin.AcceptedCommit,false,RuleEventKind.LegalContact,PlayerSlot.B2);
            Assert.That(new ContactEffectGate().TryAccept(wrong,wrong.ContactEffects[0],SessionMode.ConnectedSession,true),Is.False);
        }
        [Test] public void LocalContactKeepsItsHitterAndCannotReplayForTheOtherViewport()
        {
            var local=Frame(3,ContactEffectOrigin.LocalPreview,true,effectSlot:PlayerSlot.B1);var gate=new ContactEffectGate();
            Assert.That(local.ContactEffects[0].Slot,Is.EqualTo(PlayerSlot.B1));
            Assert.That(gate.TryAccept(local,local.ContactEffects[0],SessionMode.LocalPreview,false),Is.True);
            Assert.That(gate.TryAccept(local,local.ContactEffects[0],SessionMode.LocalPreview,false),Is.False);
            Assert.That(gate.TryAccept(local,local.ContactEffects[0],SessionMode.ConnectedSession,true),Is.False);
        }
        [TestCase("RacketTeal")] [TestCase("RacketCoral")]
        public void ImportedRacketHasAGripPivotAndBothSocketAttachments(string name)
        {
            var asset = Resources.Load<GameObject>("MotionTennis/Equipment/"+name); Assert.That(asset,Is.Not.Null);
            var instance = UnityEngine.Object.Instantiate(asset); var socket = new GameObject("Test hand socket");
            try
            {
                var art = instance.GetComponent<EquipmentAssetView>(); Assert.That(art,Is.Not.Null); Assert.That(art.HasUsableBasis,Is.True);
                int triangles = instance.GetComponentsInChildren<MeshFilter>(true).Sum(m => m.sharedMesh.triangles.Length/3);
                Assert.That(triangles,Is.InRange(1000,3000));
                Assert.That(instance.GetComponentsInChildren<Collider>(true),Is.Empty);
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true)) Assert.That(renderer.sharedMaterials.Length,Is.LessThanOrEqualTo(2));
                foreach (bool right in new[] { true,false })
                {
                    socket.transform.rotation = Quaternion.Euler(25,right ? 90 : -90,10);
                    art.MountTo(socket.transform,right);
                    Assert.That(Vector3.Distance(art.GripOrigin.position,socket.transform.position),Is.LessThan(.001f));
                    Assert.That(Vector3.Distance(art.FaceCenter.position,socket.transform.TransformPoint(new Vector3(0,0,.43f))),Is.LessThan(.002f));
                    Assert.That(Vector3.Dot(art.FaceNormal,socket.transform.up),Is.GreaterThan(.99f));
                    Assert.That(instance.transform.localScale,Is.EqualTo(Vector3.one));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); UnityEngine.Object.DestroyImmediate(socket); }
        }
        [Test] public void BallAssetIsMetreScaleAndHasNoPhysicsCollider()
        {
            var asset = Resources.Load<GameObject>("MotionTennis/Equipment/TennisBall"); Assert.That(asset,Is.Not.Null);
            var instance = UnityEngine.Object.Instantiate(asset);
            try
            {
                var art = instance.GetComponent<EquipmentAssetView>(); Assert.That(art.NominalBallRadiusM,Is.EqualTo(.0335f).Within(.00001f));
                float radius = 0;
                foreach (var mesh in instance.GetComponentsInChildren<MeshFilter>(true)) foreach (var vertex in mesh.sharedMesh.vertices)
                    radius = Mathf.Max(radius,(mesh.transform.TransformPoint(vertex)-instance.transform.position).magnitude);
                Assert.That(radius,Is.InRange(.033f,.034f)); Assert.That(instance.GetComponentsInChildren<Collider>(true),Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
    }
}
