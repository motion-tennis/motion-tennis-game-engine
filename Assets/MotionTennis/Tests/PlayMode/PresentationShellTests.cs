using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotionTennis.Presentation.Tests
{
    public sealed class PresentationShellTests
    {
        private PresentationShell shell;

        [UnitySetUp]
        public IEnumerator LoadPreview()
        {
            yield return SceneManager.LoadSceneAsync("MotionTennisPreview");
            yield return null;
            shell = Object.FindFirstObjectByType<PresentationShell>();
            Assert.That(shell, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator ScreenFlowAndAllFixturesShareOneSnapshot()
        {
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Start));
            shell.ShowScreen(ShellScreen.Lobby);
            shell.ShowScreen(ShellScreen.Match);
            foreach (MockFixture fixture in System.Enum.GetValues(typeof(MockFixture)))
            {
                shell.SelectFixture(fixture);
                yield return null;
                yield return null;
                Assert.That(shell.LastFrame, Is.Not.Null);
                Assert.That(shell.TeamA.LastFrame, Is.SameAs(shell.LastFrame));
                Assert.That(shell.TeamB.LastFrame, Is.SameAs(shell.LastFrame));
            }
            shell.SelectFixture(MockFixture.Finished);
            yield return null;
            yield return null;
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Results));
            int events = shell.DisplayedEventCount;
            shell.SelectFixture(MockFixture.Finished);
            yield return null;
            Assert.That(shell.DisplayedEventCount, Is.EqualTo(events));
            shell.ShowScreen(ShellScreen.Lobby);
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ConnectedModeRejectsAbsentAndMockProvidersWithoutFallback()
        {
            shell.SetSessionMode(SessionMode.ConnectedSession);
            yield return null;
            Assert.That(shell.LastFrame, Is.Null);
            Assert.That(shell.TeamA.LastFrame, Is.Null);
            Assert.That(shell.TeamB.LastFrame, Is.Null);
            Assert.That(shell.VisibleError, Does.Contain("no real state provider"));
            shell.SetConnectedProvider(Object.FindFirstObjectByType<MockMatchProvider>());
            yield return null;
            Assert.That(shell.LastFrame, Is.Null);
            Assert.That(shell.Mode, Is.EqualTo(SessionMode.ConnectedSession));
            shell.SetSessionMode(SessionMode.LocalPreview);
            yield return null;
            Assert.That(shell.LastFrame, Is.Not.Null);
            Assert.That(shell.VisibleError, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ReplacementProviderFeedsBothConsumersWithoutMockFallback()
        {
            var go = new GameObject("Test connected provider / synthetic frame");
            var adapter = go.AddComponent<TestPresentationProvider>();
            shell.SetConnectedProvider(adapter);
            shell.SetSessionMode(SessionMode.ConnectedSession);
            shell.ShowScreen(ShellScreen.Match);
            yield return null;
            Assert.That(shell.LastFrame, Is.SameAs(adapter.Frame));
            Assert.That(shell.TeamA.LastFrame, Is.SameAs(adapter.Frame));
            Assert.That(shell.TeamB.LastFrame, Is.SameAs(adapter.Frame));
            Assert.That(shell.VisibleError, Is.Empty);
            Assert.That(shell.Input.GameplayEnabled, Is.False, "Connected presentation cannot generate gameplay decisions.");
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator HeldConfirmCannotBecomeSwingButFreshPressCan()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                shell.SelectFixture(MockFixture.Rally);
                shell.ShowScreen(ShellScreen.Lobby);
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                yield return null;
                yield return null;
                yield return null;
                Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Match), "UI Submit should open the match preview.");
                Assert.That(shell.PreviewSwingCount, Is.Zero, "Held UI confirm must be consumed.");
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                yield return null;
                Assert.That(shell.PreviewSwingCount, Is.EqualTo(1));
                yield return null;
                yield return null;
                Assert.That(shell.PreviewSwingCount, Is.EqualTo(1), "Holding a button must not repeat swings.");
                shell.ShowScreen(ShellScreen.Lobby);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                Assert.That(shell.PreviewSwingCount, Is.EqualTo(1), "A new menu submit is not a swing.");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }
    }

    public sealed class TestPresentationProvider : MonoBehaviour, IMatchPresentationProvider
    {
        public PresentationFrame Frame { get; } = MockMatchProvider.CreateFixture(MockFixture.Rally);
        public string DisplayName => "Synthetic replacement provider / test only";
        public bool IsMock => false;
        public string UnavailableReason => string.Empty;
        public bool TryGetFrame(out PresentationFrame frame) { frame = Frame; return true; }
    }
}
