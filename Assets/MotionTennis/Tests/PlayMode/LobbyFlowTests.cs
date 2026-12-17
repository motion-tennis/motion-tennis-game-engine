using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotionTennis.Presentation.Tests
{
    public sealed class LobbyFlowTests
    {
        private PresentationShell shell;
        private LobbyCoordinator lobby;
        private LobbyPresenter view;
        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("MotionTennisLobby"); yield return null; yield return null;
            shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>(); lobby = shell.Lobby;
            shell.Bindings.LocalPreview.onClick.Invoke(); yield return null; yield return null;
            view = UnityEngine.Object.FindFirstObjectByType<LobbyPresenter>();
        }
        [UnityTest]
        public IEnumerator FourExplicitKeyboardSlotsPrepareTheExactRosterBeforeMatchRendering()
        {
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby)); Assert.That(view.Bindings.Start.interactable, Is.False);
            Assert.That(view.Bindings.StartCondition.text, Does.StartWith("A1:"));
            shell.ShowScreen(ShellScreen.Match); Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby));
            for (int i = 0; i < 4; i++)
            {
                view.Bindings.Cards[i].Select.onClick.Invoke(); yield return null;
                view.Bindings.AddKeyboard.onClick.Invoke(); yield return null;
            }
            view.Bindings.Cards[1].ChangeHand.onClick.Invoke(); yield return null; yield return null;
            Assert.That(view.Bindings.Start.interactable, Is.True);
            Assert.That(lobby.Snapshot.Slots.All(s => s.Input == LobbyInput.Keyboard && s.Stage == LobbyStage.Ready), Is.True);
            view.Bindings.Start.onClick.Invoke();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Match));
            Assert.That(shell.LastFrame.Snapshot.Configuration.Players.Count, Is.EqualTo(4));
            Assert.That(shell.LastFrame.Snapshot.Configuration.Players.Single(p => p.Slot == PlayerSlot.A2).RightHand, Is.False);
            Assert.That(shell.LastFrame.Snapshot.Configuration.Players[0].ControllerId, Is.EqualTo(lobby.Snapshot.At(PlayerSlot.A1).Identity.ControllerId));
            Assert.That(shell.TeamA.LastFrame, Is.SameAs(shell.TeamB.LastFrame));
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator RequiredFixturesDisplayDistinctReadinessAndReconnectKeepsTheReservation()
        {
            foreach (LobbyFixture fixture in Enum.GetValues(typeof(LobbyFixture)))
            {
                Assert.That(lobby.SelectFixture(fixture), Is.True); yield return null; yield return null;
                Assert.That(view.Bindings.Start.interactable, Is.EqualTo(fixture == LobbyFixture.FourReady));
                Assert.That(view.Bindings.Mode.text, Does.Contain("LOCAL PREVIEW"));
                Assert.That(view.Bindings.Notice.text, Does.Contain("MOCK"));
            }
            lobby.SelectFixture(LobbyFixture.Disconnect); yield return null;
            var before = lobby.Snapshot.At(PlayerSlot.A1); view.Bindings.Cards[0].Retry.onClick.Invoke(); yield return null;
            Assert.That(lobby.Snapshot.At(PlayerSlot.A1).Identity, Is.SameAs(before.Identity));
            Assert.That(lobby.Snapshot.At(PlayerSlot.A1).Stage, Is.EqualTo(LobbyStage.Connecting));
            Assert.That(view.Bindings.Start.interactable, Is.False);
        }
        [UnityTest]
        public IEnumerator MockConfirmationDoesNotSkipBarriersAndPlayingLocksEditingUntilPause()
        {
            lobby.SelectFixture(LobbyFixture.Workflow); lobby.SelectSlot(PlayerSlot.A1);
            lobby.Submit(LobbyCommandKind.AdvanceMockStep); lobby.Submit(LobbyCommandKind.AdvanceMockStep); yield return null;
            view.Bindings.Cards[0].Details.onClick.Invoke(); view.Bindings.Confirm.onClick.Invoke(); yield return null;
            Assert.That(lobby.Snapshot.At(PlayerSlot.A1).Stage, Is.EqualTo(LobbyStage.AwaitingInstallAck));
            Assert.That(view.Bindings.Start.interactable, Is.False);
            for (int i = 0; i < 3; i++) lobby.Submit(LobbyCommandKind.AdvanceMockStep);
            yield return null; view.Bindings.Start.onClick.Invoke(); for (int i = 0; i < 5; i++) yield return null;
            shell.SelectFixture(MockFixture.Rally); yield return null; yield return null; shell.ShowScreen(ShellScreen.Lobby); yield return null;
            Assert.That(lobby.SafeToEdit, Is.False); Assert.That(view.Bindings.Cards[0].ChangeHand.interactable, Is.False);
            Assert.That(lobby.Submit(LobbyCommandKind.ChangeHand), Is.False);
            view.Bindings.Pause.onClick.Invoke(); yield return null; yield return null;
            Assert.That(lobby.SafeToEdit, Is.True); Assert.That(view.Bindings.Cards[0].ChangeHand.interactable, Is.True);
        }
        [UnityTest]
        public IEnumerator ConnectedModeRejectsMissingAndMockAdaptersWithoutReadyFallback()
        {
            lobby.SelectFixture(LobbyFixture.FourReady); view.Bindings.UseConnected.onClick.Invoke(); yield return null; yield return null;
            Assert.That(lobby.Snapshot, Is.Null); Assert.That(view.Bindings.Start.interactable, Is.False);
            Assert.That(view.Bindings.AddKeyboard.interactable, Is.False);
            Assert.That(view.Bindings.StartCondition.text, Does.Contain("adapter unavailable"));
            lobby.SetConnectedAdapter(lobby.LocalAdapter); yield return null;
            Assert.That(lobby.Snapshot, Is.Null); Assert.That(lobby.HasConnectedAdapter, Is.False);
            view.Bindings.UseLocal.onClick.Invoke(); yield return null; yield return null;
            Assert.That(lobby.Snapshot.Slots.Count, Is.EqualTo(4)); Assert.That(view.Bindings.Start.interactable, Is.True);
            Assert.That(shell.Mode, Is.EqualTo(SessionMode.LocalPreview));
        }
        [UnityTest]
        public IEnumerator EscapeClosesSetupDetailsBeforeLeavingTheLobby()
        {
            var previous = InputSystem.settings; var temporary = UnityEngine.Object.Instantiate(previous);
#if UNITY_EDITOR
            temporary.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            temporary.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings = temporary;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                view.Bindings.Cards[0].Details.onClick.Invoke(); Assert.That(view.DialogOpen, Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return null; yield return null;
                Assert.That(view.DialogOpen, Is.False); Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return null; yield return null;
                Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Start));
            }
            finally { InputSystem.RemoveDevice(keyboard); InputSystem.settings = previous; UnityEngine.Object.Destroy(temporary); }
        }
    }
}
