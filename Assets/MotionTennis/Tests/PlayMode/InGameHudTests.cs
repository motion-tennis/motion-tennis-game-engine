using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotionTennis.Presentation.Tests
{
    public sealed class InGameHudTests
    {
        private PresentationShell shell;
        private InGameHud hud;
        private MenuPreferences preferences;
        private bool savedCues;
        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("MotionTennisHUD"); yield return null; yield return null;
            shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>(); preferences = UnityEngine.Object.FindFirstObjectByType<MenuPreferences>(); savedCues = preferences.TrainingCues;
            shell.Bindings.LocalPreview.onClick.Invoke(); yield return null; yield return null;
            shell.Lobby.SelectFixture(LobbyFixture.FourReady); shell.Lobby.RequestStart();
            for (int i = 0; i < 5; i++) yield return null;
            hud = UnityEngine.Object.FindFirstObjectByType<InGameHud>(); Assert.That(hud, Is.Not.Null);
        }
        [TearDown] public void Restore() { if (preferences != null) preferences.SetTrainingCues(savedCues); }
        [UnityTest]
        public IEnumerator AllHudFixturesShareOneSnapshotAndScoresStayProviderOwned()
        {
            foreach (HudFixture fixture in Enum.GetValues(typeof(HudFixture)))
            {
                hud.SelectFixture(fixture); yield return null; yield return new WaitForEndOfFrame();
                Assert.That(hud.LastFrame, Is.SameAs(shell.LastFrame)); Assert.That(shell.TeamA.LastFrame, Is.SameAs(shell.TeamB.LastFrame));
                Assert.That(shell.Bindings.Score.text, Is.EqualTo(HudText.Score(shell.LastFrame.Snapshot, shell.LastFrame.Hud)));
                if (fixture != HudFixture.Practice) foreach (var t in hud.Bindings.Teams) Assert.That(t.ContactIndicator.gameObject.activeSelf, Is.False);
            }
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator PersistentWarningsSurviveHiddenDiagnosticsAndPracticeCanBeDisabled()
        {
            foreach (var fixture in new[] { HudFixture.TechnicalPause, HudFixture.Disconnected, HudFixture.Stale, HudFixture.TrackingLost })
            {
                hud.SelectFixture(fixture); yield return null; yield return new WaitForEndOfFrame();
                hud.Bindings.Diagnostics.SetActive(false); yield return null;
                Assert.That(shell.VisibleError, Is.Not.Empty); Assert.That(shell.Bindings.ErrorBanner.activeInHierarchy, Is.True);
            }
            preferences.SetTrainingCues(true); hud.SelectFixture(HudFixture.Practice); yield return null; yield return new WaitForEndOfFrame();
            Assert.That(hud.Bindings.Teams[0].LandingMarker.gameObject.activeSelf, Is.True);
            preferences.SetTrainingCues(false); yield return null; yield return new WaitForEndOfFrame();
            foreach (var team in hud.Bindings.Teams) Assert.That(team.LandingMarker.gameObject.activeSelf, Is.False);
            Assert.That(hud.Bindings.DiagnosticsText.text, Does.Contain("Latency: Unavailable"));
            Assert.That(hud.Bindings.DiagnosticsText.text, Does.Contain("Battery: Unavailable"));
        }
        [UnityTest]
        public IEnumerator StreamingPracticeFramesDoNotResetKeyboardOwnershipOrAwardPoints()
        {
            var original = InputSystem.settings; var settings = UnityEngine.Object.Instantiate(original);
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                hud.SelectFixture(HudFixture.Practice);
                for (int i = 0; i < 6; i++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F)); yield return null; yield return new WaitForEndOfFrame();
                Assert.That(hud.Feedback.AcceptedEvents, Is.EqualTo(1)); Assert.That(hud.Bindings.Teams[0].Timing.text, Is.Not.Empty);
                Assert.That(hud.Bindings.Teams[1].Timing.text, Is.Empty);
                Assert.That(shell.LastFrame.Snapshot.Score.PointsA, Is.EqualTo(PointScore.Love));
                yield return null; yield return new WaitForEndOfFrame(); Assert.That(hud.Feedback.AcceptedEvents, Is.EqualTo(1));
            }
            finally { InputSystem.RemoveDevice(keyboard); InputSystem.settings = original; UnityEngine.Object.Destroy(settings); }
        }
        [UnityTest]
        public IEnumerator ConnectedPresentationNeverShowsPreviewPredictions()
        {
            var go = new GameObject("Synthetic HUD adapter"); var source = go.AddComponent<SyntheticHudProvider>();
            shell.SetConnectedProvider(source); shell.SetSessionMode(SessionMode.ConnectedSession);
            yield return null; yield return null; hud.Refresh();
            foreach (var team in hud.Bindings.Teams)
            { Assert.That(team.ContactIndicator.gameObject.activeSelf, Is.False); Assert.That(team.LandingMarker.gameObject.activeSelf, Is.False); }
            Assert.That(hud.Bindings.Teams[0].InputHint.text, Does.StartWith("Serve phase:"));
            UnityEngine.Object.Destroy(go);
        }
    }
    public sealed class SyntheticHudProvider : MonoBehaviour, IMatchPresentationProvider
    {
        private readonly PreviewHudSimulation source = new PreviewHudSimulation();
        private void Awake() => source.Select(HudFixture.Practice);
        public bool IsMock => false;
        public string DisplayName => "Synthetic provider for HUD isolation test";
        public string UnavailableReason => "";
        public bool TryGetFrame(out PresentationFrame frame) { frame = source.GetFrame(null, 1); return true; }
    }
}
