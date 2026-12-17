using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [DefaultExecutionOrder(-50)]
    public sealed class LobbyCoordinator : MonoBehaviour
    {
        [SerializeField] private PresentationShell shell;
        [SerializeField] private MockLobbyAdapter localAdapter;
        [SerializeField] private MonoBehaviour connectedAdapter;
        private ILobbyStatusControlAdapter selected;
        private MonoBehaviour localOverride;
        public bool UsesNetworkRackets => shell.Mode==SessionMode.LocalPreview&&localOverride is PiMockLobbyAdapter;
        public PiMockLobbyAdapter RacketAdapter => localOverride as PiMockLobbyAdapter;
        private ulong preparedRevision;
        private bool preparing;
        public LobbySnapshot Snapshot { get; private set; }
        public string CommandError { get; private set; } = string.Empty;
        public bool IsMock => selected != null && selected.IsMock;
        public bool SafeToEdit => shell.Screen == ShellScreen.Lobby && shell.LastFrame?.Snapshot.Phase != MatchPhase.Playing &&
            (shell.Mode == SessionMode.LocalPreview || Snapshot?.CanEditAssignments == true);
        public PlayerSlot SelectedSlot { get; private set; } = PlayerSlot.A1;
        public event Action Changed;
        public PresentationShell Shell => shell;
        public MockLobbyAdapter LocalAdapter => localAdapter;
        public bool HasConnectedAdapter => connectedAdapter != null && connectedAdapter is ILobbyStatusControlAdapter adapter && !adapter.IsMock;
        public string FirstUnmet
        {
            get
            {
                if (selected == null || Snapshot == null) return shell.Mode == SessionMode.ConnectedSession ?
                    "Connected lobby adapter unavailable. Use Local Preview or configure a real adapter." : "Lobby status unavailable.";
                string reason = LobbyReadiness.FirstUnmet(Snapshot, shell.Mode == SessionMode.ConnectedSession);
                if (!string.IsNullOrEmpty(reason)) return reason;
                if (shell.LastFrame == null || shell.Mode == SessionMode.ConnectedSession && !shell.HasConnectedProvider) return "Match state provider unavailable.";
                if (shell.Mode == SessionMode.ConnectedSession && (shell.LastFrame.Snapshot.Phase == MatchPhase.Paused || shell.LastFrame.Snapshot.Phase == MatchPhase.Finished))
                    return "Await a valid authoritative resume or a new accepted match setup.";
                if (shell.Mode == SessionMode.ConnectedSession && !LobbyReadiness.MatchesCommittedRoster(Snapshot, shell.LastFrame.Snapshot))
                    return "Await committed match setup matching this exact session and roster.";
                return string.Empty;
            }
        }
        public void Configure(PresentationShell value, MockLobbyAdapter preview) { shell = value; localAdapter = preview; }
        public void SetConnectedAdapter(MonoBehaviour value) { connectedAdapter = value; Poll(); }
        public void SetLocalAdapterOverride(MonoBehaviour value)
        {
            if(value!=null&&(!(value is ILobbyStatusControlAdapter a)||!a.IsMock))throw new ArgumentException("A local lobby override must explicitly be Mock.");
            localOverride=value;preparedRevision=0;Poll();
        }
        private void LateUpdate() => Poll();
        public void Poll()
        {
            var next = shell.Mode == SessionMode.LocalPreview ? (localOverride as ILobbyStatusControlAdapter??localAdapter) :
                HasConnectedAdapter ? connectedAdapter as ILobbyStatusControlAdapter : null;
            LobbySnapshot state = null;
            if (next != null && !next.TryGetSnapshot(out state)) state = null;
            if (ReferenceEquals(selected, next) && ReferenceEquals(Snapshot, state)) return;
            selected = next; Snapshot = state; Changed?.Invoke();
        }
        public void SelectSlot(PlayerSlot slot)
        {
            if (!Enum.IsDefined(typeof(PlayerSlot), slot)) { Fail("Choose an explicit valid slot."); return; }
            SelectedSlot = slot; CommandError = string.Empty; Changed?.Invoke();
        }
        public bool Submit(LobbyCommandKind kind, PlayerSlot destination = default, uint candidate = 0,
            ulong? reviewedRevision = null, Guid? reviewedToken = null)
        {
            Poll();
            if (selected == null || Snapshot == null) return Fail("No status/control adapter is available.");
            if (!SafeToEdit) return Fail("Pause the preview before editing assignments.");
            if (!IsMock && (kind == LobbyCommandKind.AddKeyboard || kind == LobbyCommandKind.AdvanceMockStep))
                return Fail("Keyboard and Mock-step controls are unavailable in Connected Session.");
            var s = Snapshot.At(SelectedSlot);
            if (s == null) return Fail("The lobby projection is missing the selected stable slot.");
            var command = new LobbyCommand(kind, SelectedSlot, reviewedRevision ?? Snapshot.Revision,
                reviewedToken ?? s.BindingToken, destination, candidate);
            if (!selected.Submit(command, out var reason)) return Fail(reason);
            CommandError = string.Empty; Poll(); Changed?.Invoke(); return true;
        }
        public bool SelectFixture(LobbyFixture fixture)
        {
            Poll();
            if (shell.Mode != SessionMode.LocalPreview || !IsMock || !SafeToEdit || UsesNetworkRackets) return Fail("Mock fixtures require the separate fixture/keyboard lobby.");
            localAdapter.Model.SelectFixture(fixture); CommandError = string.Empty; Poll(); return true;
        }
        public void PausePreview()
        {
            if (shell.Mode != SessionMode.LocalPreview || shell.Screen != ShellScreen.Lobby) return;
            shell.PauseLocalPreviewForSetup(); Changed?.Invoke();
        }
        public bool IsPreparedForFrame() => string.IsNullOrEmpty(FirstUnmet) &&
            (shell.Mode == SessionMode.ConnectedSession || Snapshot.Revision == preparedRevision &&
                shell.LastFrame.Snapshot.Configuration.RosterRevision == shell.PreviewProvider.PreviewRosterRevision);
        public void RequestStart()
        {
            Poll(); if (!string.IsNullOrEmpty(FirstUnmet)) { Fail(FirstUnmet); return; }
            if (preparing) return;
            if (IsPreparedForFrame()) { shell.ShowScreen(ShellScreen.Match); return; }
            if (!SafeToEdit) { Fail("Pause before preparing a changed preview roster."); return; }
            preparing = true; StartCoroutine(PreparePreview());
        }
        private IEnumerator PreparePreview()
        {
            ulong expected = Snapshot.Revision;
            shell.PreviewProvider.SetPreviewRoster(Snapshot.Slots.Select(s => s.ToPreviewBinding()));
            shell.ClearPreviewEventHistory();
            // Wait for the shell's normal single poll to present this roster; never poll a second match frame here.
            yield return null; yield return null;
            Poll(); preparing = false;
            if (shell.Mode != SessionMode.LocalPreview || Snapshot == null || Snapshot.Revision != expected)
            { Fail("Lobby changed while preparing. Review the current roster."); yield break; }
            preparedRevision = expected;
            if (!IsPreparedForFrame()) { Fail("Await the prepared preview frame, then retry Start Match."); yield break; }
            CommandError = string.Empty; shell.ShowScreen(ShellScreen.Match);
        }
        private bool Fail(string reason) { CommandError = reason; Changed?.Invoke(); return false; }
    }
}
