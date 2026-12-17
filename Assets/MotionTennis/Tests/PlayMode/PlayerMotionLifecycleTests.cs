using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MotionTennis.Presentation.Tests
{
    public sealed class PlayerMotionLifecycleTests
    {
        [UnityTest] public IEnumerator RepeatedSnapshotsKeepRootsEnabledAndIdleFeetPlantedThenPauseThePose()
        {
            var owner = new GameObject("Player motion lifecycle test"); owner.SetActive(false);
            GameObject contactContext=null;
            var world = owner.AddComponent<SharedMatchWorld>();
            var roots = new Transform[4]; var probes = new PlayerActivationProbe[4];
            var players = new TennisPlayerVisual[4]; var drivers = new PlayerMotionPresentation[4];
            for (int i = 0; i < 4; i++)
            {
                roots[i] = new GameObject("Player root "+i).transform; roots[i].SetParent(owner.transform);
                probes[i] = roots[i].gameObject.AddComponent<PlayerActivationProbe>();
            }
            var ball = new GameObject("Ball").transform; ball.SetParent(owner.transform);
            world.Configure(null,roots,ball,System.Array.Empty<TeamCameraRig>());
            var ready = MockMatchProvider.CreateFixture(MockFixture.Ready); world.SetFrame(ready);
            owner.SetActive(true); world.RefreshForReview();
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    var asset = Resources.Load<GameObject>("MotionTennis/Players/"+(PlayerSlot)(i+1)); Assert.That(asset,Is.Not.Null);
                    players[i] = Object.Instantiate(asset,roots[i],false).GetComponent<TennisPlayerVisual>();
                    players[i].transform.localRotation = players[i].FacingCorrection;
                    drivers[i] = players[i].gameObject.AddComponent<PlayerMotionPresentation>(); drivers[i].Configure(world,(PlayerSlot)(i+1),players[i]);
                }
                yield return null; yield return new WaitForEndOfFrame();
                var enables = probes.Select(p => p.Enables).ToArray();
                var feet = players.Select(p => p.Joint("LeftFoot").position).ToArray();
                var chest = players.Select(p => p.Joint("Chest").localRotation).ToArray();
                yield return new WaitForSecondsRealtime(.4f); yield return new WaitForEndOfFrame();
                for (int i = 0; i < 4; i++)
                {
                    Assert.That(probes[i].Enables,Is.EqualTo(enables[i]),"Repeated snapshots must not restart avatar objects.");
                    Assert.That(probes[i].Disables,Is.Zero);
                    Assert.That(Vector3.Distance(feet[i],players[i].Joint("LeftFoot").position),Is.LessThan(.002f));
                    Assert.That(Vector3.Distance(roots[i].position,CourtSpace.ToUnity(ready.Snapshot.Avatars.Single(a => a.Slot==(PlayerSlot)(i+1)).PositionM)),Is.LessThan(.00001f));
                    Assert.That(drivers[i].LastFrame,Is.SameAs(world.LastFrame));
                    Assert.That(drivers[i].AppliedRenderFrame,Is.EqualTo(world.AppliedRenderFrame));
                    Assert.That(Quaternion.Angle(chest[i],players[i].Joint("Chest").localRotation),Is.GreaterThan(.0001f));
                    Assert.That(players[i].GetComponentInChildren<Animator>(true).enabled,Is.False);
                }
                Assert.That(Quaternion.Angle(players[0].Joint("Chest").localRotation,players[1].Joint("Chest").localRotation),Is.GreaterThan(.0001f));
                // Supply an explicit local-preview context without starting listeners or a shell UI.
                contactContext=new GameObject("Contact test context");contactContext.SetActive(false);
                var context=contactContext.AddComponent<PresentationShell>();context.ConfigureWorld(world);
                const System.Reflection.BindingFlags hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(PresentationShell).GetField("<Screen>k__BackingField",hidden).SetValue(context,ShellScreen.Match);
                foreach(var driver in drivers)typeof(PlayerMotionPresentation).GetField("shell",hidden).SetValue(driver,context);
                var key=new VisualEventKey(ready.Snapshot.GameSessionId,1,77,0);
                var hit=new PresentationFrame(ready.Snapshot,1,77,System.Array.Empty<VisualEvent>(),
                    new HudProjection("Contact regression",System.Array.Empty<SlotHudStatus>(),unscoredPractice:true),
                    new[]{new ContactEffectEvent(key,ContactEffectKind.RacketContact,ContactEffectOrigin.LocalPreview,new WorldVector(0,1,0),PlayerSlot.A1)});
                world.SetFrame(hit);yield return null;yield return new WaitForEndOfFrame();
                Assert.That(drivers[0].ContactReactionCount,Is.EqualTo(1));Assert.That(drivers[0].State,Is.EqualTo(PlayerMotionState.Contact));
                for(int i=1;i<4;i++)Assert.That(drivers[i].ContactReactionCount,Is.Zero,"Only the identified hitter may react.");
                yield return null;yield return null;yield return new WaitForEndOfFrame();
                Assert.That(drivers[0].ContactReactionCount,Is.EqualTo(1),"Repeated frames cannot restart a hit reaction.");
                world.SetFrame(MockMatchProvider.CreateFixture(MockFixture.Paused));
                yield return null; yield return new WaitForEndOfFrame();
                var frozen = players[0].Joints.Select(t => t.localRotation).ToArray(); float clock = drivers[0].PresentationSeconds;
                yield return new WaitForSecondsRealtime(.2f); yield return new WaitForEndOfFrame();
                Assert.That(drivers[0].State,Is.EqualTo(PlayerMotionState.Paused)); Assert.That(drivers[0].PresentationSeconds,Is.EqualTo(clock));
                for (int i = 0; i < frozen.Length; i++) Assert.That(Quaternion.Angle(frozen[i],players[0].Joints[i].localRotation),Is.LessThan(.001f));
            }
            finally { Object.Destroy(owner);if(contactContext!=null)Object.Destroy(contactContext); }
        }
    }
    public sealed class PlayerActivationProbe : MonoBehaviour
    {
        public int Enables, Disables;
        private void OnEnable() => Enables++;
        private void OnDisable() => Disables++;
    }
}
