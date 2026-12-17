using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotionTennis.Presentation.Tests
{
    public sealed class SplitScreenTests
    {
        private PresentationShell shell;
        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("MotionTennisSplitScreen");
            yield return null; yield return null;
            shell = Object.FindFirstObjectByType<PresentationShell>();
            shell.ShowScreen(ShellScreen.Match);
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator AllFixturesUseOneWorldAndOneFrameIncludingHighBall()
        {
            var world = shell.World;
            foreach (MockFixture fixture in System.Enum.GetValues(typeof(MockFixture)))
            {
                shell.SelectFixture(fixture);
                if (fixture == MockFixture.Finished) shell.ShowScreen(ShellScreen.Match);
                yield return null; yield return new WaitForEndOfFrame();
                Assert.That(world.LastFrame, Is.SameAs(shell.LastFrame));
                Assert.That(world.AvatarRoots.Length, Is.EqualTo(4));
                Assert.That(Object.FindObjectsByType<SharedMatchWorld>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<CourtAnchors>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(world.BallRoot.position, Is.EqualTo(CourtSpace.ToUnity(shell.LastFrame.Snapshot.Ball.PositionM)));
                for (int i = 0; i < 4; i++)
                {
                    var own = world.Cameras[i < 2 ? 0 : 1].transform.position;
                    var other = world.Cameras[i < 2 ? 1 : 0].transform.position;
                    Assert.That((world.AvatarRoots[i].position - own).sqrMagnitude,
                        Is.LessThan((world.AvatarRoots[i].position - other).sqrMagnitude), "Each avatar stays closer to its team's camera after an end change.");
                }
                foreach (var rig in world.Cameras)
                {
                    Assert.That(rig.LastFrame, Is.SameAs(shell.LastFrame));
                    Assert.That(rig.PresentedRenderFrame, Is.EqualTo(world.AppliedRenderFrame));
                    AssertInside(rig.Camera, world.BallRoot.position);
                    var bounds = world.BallRoot.GetComponent<MeshRenderer>().bounds;
                    var left = rig.Camera.WorldToScreenPoint(bounds.center - rig.transform.right * bounds.extents.x);
                    var right = rig.Camera.WorldToScreenPoint(bounds.center + rig.transform.right * bounds.extents.x);
                    Assert.That(Vector3.Distance(left, right), Is.GreaterThanOrEqualTo(3.9f), "The shared ball proxy must stay readable in both render textures.");
                    foreach (var root in world.AvatarRoots) { AssertInside(rig.Camera, root.position); AssertInside(rig.Camera, root.position + Vector3.up * 1.95f); }
                }
                Assert.That(shell.TeamA.LastFrame, Is.SameAs(shell.TeamB.LastFrame));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EndChangePreservesWorldSlotIdentityAndViewportOwnership()
        {
            var w = shell.World; var roots = w.AvatarRoots.ToArray();
            shell.SelectFixture(MockFixture.Rally); yield return null; yield return new WaitForEndOfFrame();
            Assert.That(w.Cameras[0].transform.position.z, Is.LessThan(0));
            Assert.That(w.Cameras[1].transform.position.z, Is.GreaterThan(0));
            shell.SelectFixture(MockFixture.EndChange); yield return null; yield return new WaitForEndOfFrame();
            Assert.That(w.Cameras[0].Team, Is.EqualTo(Team.A)); Assert.That(w.Cameras[1].Team, Is.EqualTo(Team.B));
            Assert.That(w.Cameras[0].transform.position.z, Is.GreaterThan(0));
            Assert.That(w.Cameras[1].transform.position.z, Is.LessThan(0));
            Assert.That(w.Court.transform.rotation, Is.EqualTo(Quaternion.identity));
            Assert.That(w.Court.transform.lossyScale, Is.EqualTo(Vector3.one));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(w.AvatarRoots[i], Is.SameAs(roots[i]));
                // Visual +Z points toward the net at both canonical heading conventions.
                Assert.That(Vector3.Dot(roots[i].GetChild(0).forward, -roots[i].position.normalized), Is.GreaterThan(.8f));
            }
            var views = Object.FindFirstObjectByType<SplitScreenDisplay>().Viewports;
            Assert.That(views[0].rectTransform.anchorMin.y, Is.EqualTo(.5f));
            Assert.That(views[1].rectTransform.anchorMin.y, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator ExactlyOneProviderPollAndWorldUpdatePerRenderedFrameAndNoRepeatedEvents()
        {
            var go = new GameObject("Counting presentation provider"); var p = go.AddComponent<CountingSplitProvider>();
            shell.SetConnectedProvider(p); shell.SetSessionMode(SessionMode.ConnectedSession);
            yield return null; yield return new WaitForEndOfFrame();
            shell.ShowScreen(ShellScreen.Match);
            int oldReads = p.Reads, oldApply = shell.World.ApplyCount, oldFrame = Time.frameCount;
            int events = shell.DisplayedEventCount;
            for (int i = 0; i < 4; i++) { yield return null; yield return new WaitForEndOfFrame(); }
            Assert.That(p.Reads - oldReads, Is.EqualTo(Time.frameCount - oldFrame));
            Assert.That(shell.World.ApplyCount - oldApply, Is.EqualTo(Time.frameCount - oldFrame));
            Assert.That(shell.DisplayedEventCount, Is.EqualTo(events));
            Assert.That(events, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(x => x.isActiveAndEnabled), Is.EqualTo(1));
            var canvas = Object.FindFirstObjectByType<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Assert.That(canvas.worldCamera.cullingMask, Is.EqualTo(1 << 5));
            foreach (var rig in shell.World.Cameras)
            { Assert.That(rig.Camera.targetTexture, Is.Not.Null); Assert.That(rig.Camera.cullingMask & (1 << 5), Is.Zero); }
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator ProviderLossHidesActorsAndKeepsEssentialWarningWithoutDetails()
        {
            shell.SetSessionMode(SessionMode.ConnectedSession); yield return null; yield return new WaitForEndOfFrame();
            Assert.That(shell.World.LastFrame, Is.Null); Assert.That(shell.World.BallRoot.gameObject.activeSelf, Is.False);
            Assert.That(shell.World.AvatarRoots.All(x => !x.gameObject.activeSelf), Is.True);
            Assert.That(shell.VisibleError, Does.Contain("no real state provider"));
            Assert.That(shell.Bindings.SnapshotIdentity.gameObject.activeSelf, Is.False);
        }

        private static void AssertInside(Camera camera, Vector3 point)
        {
            var p = camera.WorldToViewportPoint(point);
            Assert.That(p.z, Is.GreaterThan(camera.nearClipPlane));
            Assert.That(p.x, Is.InRange(.025f, .975f), camera.name + " horizontal clipping");
            Assert.That(p.y, Is.InRange(.025f, .975f), camera.name + " vertical clipping");
        }
    }
    public sealed class CountingSplitProvider : MonoBehaviour, IMatchPresentationProvider
    {
        public int Reads;
        private readonly PresentationFrame frame = MockMatchProvider.CreateFixture(MockFixture.Rally);
        public string DisplayName => "Synthetic counted provider";
        public bool IsMock => false;
        public string UnavailableReason => "";
        public bool TryGetFrame(out PresentationFrame value) { Reads++; value = frame; return true; }
    }
}
