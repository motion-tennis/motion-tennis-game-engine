using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MotionTennis.Presentation.Tests
{
    // User-run regression for a null ground-marker graphics cache. Not run by the agent.
    public sealed class EquipmentWorldLifecycleTests
    {
        [UnityTest] public IEnumerator GroundMarkerRestoresTransientCachesWithoutReplacingTheSharedBall()
        {
            var owner = new GameObject("Equipment lifecycle test"); owner.SetActive(false);
            var world = owner.AddComponent<SharedMatchWorld>();
            var ballRoot = new GameObject("Shared ball root").transform; ballRoot.SetParent(owner.transform);
            world.Configure(null,System.Array.Empty<Transform>(),ballRoot,System.Array.Empty<TeamCameraRig>());
            var fixture = MockMatchProvider.CreateFixture(MockFixture.Ready); world.SetFrame(fixture);
            owner.SetActive(true);
            try
            {
                yield return null; yield return new WaitForEndOfFrame();
                var equipment = owner.GetComponent<EquipmentWorldPresentation>(); Assert.That(equipment,Is.Not.Null);
                var marker = Marker(owner); Assert.That(marker,Is.Not.Null,"Import the equipment resources before running this check.");
                var sharedBall = ballRoot.GetComponentInChildren<EquipmentAssetView>(true); Assert.That(sharedBall,Is.Not.Null);
                var markerObject = marker.gameObject;

                // Emulate lost nonserialized graphics state without invoking Unity's reload UI.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(EquipmentWorldPresentation).GetField("groundProperties",flags).SetValue(equipment,null);
                typeof(EquipmentWorldPresentation).GetField("groundRenderer",flags).SetValue(equipment,null);
                yield return null; yield return new WaitForEndOfFrame();
                Assert.That(Marker(owner).gameObject,Is.SameAs(markerObject));
                AssertUpdated(owner,world,fixture,ballRoot,sharedBall);

                // Recover a genuinely destroyed renderer as well as a lost managed reference.
                Object.Destroy(Marker(owner));
                yield return null; yield return null; yield return new WaitForEndOfFrame();
                Assert.That(Marker(owner),Is.Not.Null);
                Assert.That(Marker(owner).gameObject,Is.SameAs(markerObject));
                AssertUpdated(owner,world,fixture,ballRoot,sharedBall);

                equipment.enabled = false; yield return null; equipment.enabled = true;
                yield return null; yield return new WaitForEndOfFrame();
                AssertUpdated(owner,world,fixture,ballRoot,sharedBall);
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(owner); }
        }
        private static MeshRenderer Marker(GameObject owner) => owner.GetComponentsInChildren<MeshRenderer>(true)
            .SingleOrDefault(r => r.gameObject.name == "Visual ball depth marker");
        private static void AssertUpdated(GameObject owner, SharedMatchWorld world, PresentationFrame fixture, Transform root, EquipmentAssetView visual)
        {
            var marker = Marker(owner); Assert.That(marker,Is.Not.Null);
            var properties = new MaterialPropertyBlock(); marker.GetPropertyBlock(properties);
            Assert.That(properties.GetColor("_BaseColor").a,Is.GreaterThan(0),"Recovered marker must receive its depth color.");
            Assert.That(world.LastFrame,Is.SameAs(fixture)); Assert.That(world.BallRoot,Is.SameAs(root));
            Assert.That(root.GetComponentInChildren<EquipmentAssetView>(true),Is.SameAs(visual),"Cache repair must not duplicate the visual ball.");
            var trail=owner.GetComponent<EquipmentWorldPresentation>().BallTrailRenderer;
            Assert.That(trail,Is.Not.Null);Assert.That(trail.transform.parent,Is.EqualTo(world.transform),"Trail width must be independent of ball scaling.");
            Assert.That(owner.GetComponentsInChildren<TrailRenderer>(true).Length,Is.EqualTo(1),"Both cameras use a single world trail.");
            Assert.That(trail.emitting,Is.False,"The Ready fixture cannot leave a stationary ball streak.");
        }
    }
}
