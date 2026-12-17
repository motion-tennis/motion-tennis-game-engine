using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    public enum LobbyDialog { Details, SetupLab, Reassign }
    [Serializable]
    public sealed class LobbyViewBindings
    {
        public LobbySlotCard[] Cards;
        public TMP_Text Mode, SelectedSlot, Notice, StartCondition;
        public Button AddKeyboard, SetupLab, Reassign, Pause, UseLocal, UseConnected, Start, Back;
        public CanvasGroup Body;
        public GameObject Dialog, DetailsContent, LabContent, ReassignContent, FixtureControls;
        public TMP_Text DialogTitle, DetailText, LabText, TargetText, DialogError;
        public Button DialogBack, Confirm, Reject, Discover, NextCandidate, Reserve, Advance, NextTarget, ConfirmReassign;
        public Button[] Fixtures;
    }
    [DefaultExecutionOrder(20)]
    public sealed class LobbyPresenter : MonoBehaviour
    {
        [SerializeField] private LobbyCoordinator coordinator;
        [SerializeField] private MotionTennisTheme theme;
        [SerializeField] private LobbyViewBindings view;
        private int candidateIndex, targetIndex = 2;
        private ulong reviewedRevision;
        private Guid reviewedToken;
        private LobbyDialog dialog;
        public LobbyViewBindings Bindings => view;
        public bool DialogOpen => view.Dialog.activeSelf;
        public void Configure(LobbyViewBindings bindings, MotionTennisTheme palette) { view = bindings; theme = palette; }
        public void ConfigureCoordinator(LobbyCoordinator value) => coordinator = value;
        private void Awake()
        {
            foreach (var card in view.Cards)
            {
                var slot = card.Slot;
                card.Select.onClick.AddListener(() => coordinator.SelectSlot(slot));
                card.ChangeHand.onClick.AddListener(() => { coordinator.SelectSlot(slot); coordinator.Submit(LobbyCommandKind.ChangeHand); });
                card.Retry.onClick.AddListener(() => { coordinator.SelectSlot(slot); coordinator.Submit(LobbyCommandKind.Retry); });
                card.Details.onClick.AddListener(() => { coordinator.SelectSlot(slot); OpenDialog(LobbyDialog.Details); });
            }
            view.AddKeyboard.onClick.AddListener(() => { if(coordinator.UsesNetworkRackets)OpenDialog(LobbyDialog.SetupLab);else coordinator.Submit(LobbyCommandKind.AddKeyboard); });
            view.SetupLab.onClick.AddListener(() => { if(coordinator.UsesNetworkRackets)coordinator.Submit(LobbyCommandKind.InstallRoster);else OpenDialog(LobbyDialog.SetupLab); });
            view.Reassign.onClick.AddListener(() => { if(coordinator.UsesNetworkRackets)coordinator.Submit(LobbyCommandKind.ReleaseReservation);else OpenDialog(LobbyDialog.Reassign); });
            view.Pause.onClick.AddListener(coordinator.PausePreview);
            view.UseLocal.onClick.AddListener(() => { coordinator.Shell.SetSessionMode(SessionMode.LocalPreview); coordinator.Poll(); });
            view.UseConnected.onClick.AddListener(() => { coordinator.Shell.SetSessionMode(SessionMode.ConnectedSession); coordinator.Poll(); });
            view.DialogBack.onClick.AddListener(Back);
            view.Discover.onClick.AddListener(() => { coordinator.Submit(LobbyCommandKind.Discover); candidateIndex = 0; });
            view.NextCandidate.onClick.AddListener(() => candidateIndex++);
            view.Reserve.onClick.AddListener(() =>
            {
                if(coordinator.Submit(LobbyCommandKind.ReserveCandidate,candidate:Candidate()?.ControllerId??0)&&coordinator.UsesNetworkRackets)OpenDialog(LobbyDialog.Details);
            });
            view.Advance.onClick.AddListener(() => coordinator.Submit(LobbyCommandKind.AdvanceMockStep));
            view.Confirm.onClick.AddListener(() => SubmitReviewed(LobbyCommandKind.Confirm));
            view.Reject.onClick.AddListener(() => SubmitReviewed(LobbyCommandKind.Reject));
            view.NextTarget.onClick.AddListener(() => targetIndex = (targetIndex + 1) % 4);
            view.ConfirmReassign.onClick.AddListener(() =>
            {
                if (coordinator.Submit(LobbyCommandKind.Reassign, (PlayerSlot)(targetIndex + 1), reviewedRevision: reviewedRevision, reviewedToken: reviewedToken)) Back();
            });
            for (int i = 0; i < view.Fixtures.Length; i++)
            { var fixture = (LobbyFixture)i; view.Fixtures[i].onClick.AddListener(() => coordinator.SelectFixture(fixture)); }
            coordinator.Shell.BackAtLobbyRequested += Back;
            view.Dialog.SetActive(false); view.Body.interactable = true;
        }
        private void OnEnable() { if (view != null && view.Dialog != null) { view.Dialog.SetActive(false); view.Body.interactable = true; view.Body.blocksRaycasts = true; } }
        private void Update() => Refresh();
        public void Refresh()
        {
            var state = coordinator.Snapshot; var selected = state?.At(coordinator.SelectedSlot);
            bool local = coordinator.Shell.Mode == SessionMode.LocalPreview, safe = coordinator.SafeToEdit;
            bool network=coordinator.UsesNetworkRackets;
            view.Mode.text = network?(coordinator.RacketAdapter.IsRawDiagnosticMode?"RAW UDP DIAGNOSTICS / no controller assignment":
                "LOCAL PREVIEW / PHYSICS UDP RACKETS"):local ? "LOCAL PREVIEW / keyboard + explicitly Mock setup" : "CONNECTED SESSION / real adapter required";
            Label(view.AddKeyboard,network?"Connect Racket":"Add Keyboard Player");
            Label(view.SetupLab,network?"Apply Preview Setup":"Controller Setup / Mock Lab");
            Label(view.Reassign,network?"Release Local Slot":"Reassign");
            view.SelectedSlot.text = "Selected: " + coordinator.SelectedSlot + " / Team " + ((int)coordinator.SelectedSlot <= 2 ? "A" : "B");
            view.Notice.text = !string.IsNullOrEmpty(coordinator.CommandError) ? coordinator.CommandError : state?.Notice ?? "No real lobby status adapter is configured. No mock fallback.";
            if (coordinator.Shell.LastFrame?.Snapshot.Phase == MatchPhase.Playing && string.IsNullOrEmpty(coordinator.CommandError))
                view.Notice.text = "Match is playing. Pause before changing assignments. A changed roster starts fresh without transferring score.";
            string condition = coordinator.FirstUnmet;
            view.StartCondition.text = string.IsNullOrEmpty(condition) ? (network?"4 / 4 locally confirmed / live UDP input. Contacts: F/G/K/L. No remote setup ACK.":local ? "4 / 4 ready for LOCAL PREVIEW. No live gameplay or hardware." : "4 / 4 ready; committed setup matches.") : condition;
            view.Start.interactable = string.IsNullOrEmpty(condition);
            view.AddKeyboard.interactable = local && coordinator.IsMock && safe && selected != null && !selected.Occupied;
            view.SetupLab.interactable = state != null&&(!network||safe&&!string.IsNullOrEmpty(condition)); view.Reassign.interactable = safe && selected != null && selected.Occupied;
            view.Pause.interactable = local && !safe; view.UseLocal.interactable = !local; view.UseConnected.interactable = local;
            foreach (var card in view.Cards) card.Bind(state?.At(card.Slot), coordinator.IsMock, safe && state != null, card.Slot == coordinator.SelectedSlot, theme,network);
            if (!DialogOpen)
            {
                var focused = EventSystem.current.currentSelectedGameObject?.GetComponent<Selectable>();
                if (focused != null && !focused.IsInteractable()) EventSystem.current.SetSelectedGameObject(
                    view.AddKeyboard.interactable ? view.AddKeyboard.gameObject : view.Cards[(int)coordinator.SelectedSlot - 1].Select.gameObject);
            }
            if (DialogOpen) RefreshDialog();
        }
        private LobbyCandidate Candidate()
        {
            var list = coordinator.Snapshot?.Candidates;
            return list == null || list.Count == 0 ? null : list[candidateIndex % list.Count];
        }
        public void OpenDialog(LobbyDialog kind)
        {
            if(kind==LobbyDialog.SetupLab&&coordinator.UsesNetworkRackets)
            {
                uint suggested=coordinator.RacketAdapter.SuggestedId(coordinator.SelectedSlot);
                var candidates=coordinator.Snapshot?.Candidates;candidateIndex=0;
                if(candidates!=null)for(int i=0;i<candidates.Count;i++)if(candidates[i].ControllerId==suggested) { candidateIndex=i;break; }
            }
            dialog = kind; reviewedRevision = coordinator.Snapshot?.Revision ?? 0;
            reviewedToken = coordinator.Snapshot?.At(coordinator.SelectedSlot)?.BindingToken ?? Guid.Empty;
            view.Dialog.SetActive(true); view.Body.interactable = false; view.Body.blocksRaycasts = false;
            view.DetailsContent.SetActive(kind == LobbyDialog.Details); view.LabContent.SetActive(kind == LobbyDialog.SetupLab); view.ReassignContent.SetActive(kind == LobbyDialog.Reassign);
            RefreshDialog(); EventSystem.current.SetSelectedGameObject(view.DialogBack.gameObject);
        }
        private void RefreshDialog()
        {
            var s = coordinator.Snapshot?.At(coordinator.SelectedSlot) ?? new LobbySlot(coordinator.SelectedSlot);
            bool current = reviewedRevision == coordinator.Snapshot?.Revision && reviewedToken == s.BindingToken;
            bool safe = coordinator.SafeToEdit;
            view.DialogError.text = !string.IsNullOrEmpty(coordinator.CommandError) ? coordinator.CommandError : coordinator.Snapshot?.Notice ?? "Adapter unavailable.";
            if (dialog == LobbyDialog.Details)
            {
                view.DialogTitle.text = "BINDING DETAILS / " + s.Slot;
                var id = s.Identity;
                view.DetailText.text = "Team " + s.Team + " / " + s.Slot + " / " + s.Name + " / " + (s.RightHand ? "Right" : "Left") + " hand\n" +
                    "Input: " + s.Input + " / " + LobbySlotCard.StageLabel(s.Stage) + "\n\n" +
                    "Controller: " + (id == null ? "unassigned" : id.ControllerId + " / boot " + id.BootSession) + "\n" +
                    "Person: " + (id == null ? "unassigned" : id.PersonId + " / tracking " + id.TrackingSession) + "\n" +
                    "Association: v" + s.AssociationVersion + " / Calibration: " + s.CalibrationId + "\n" +
                    "Binding token: " + s.BindingToken + "\n" +
                    "Install ACK: " + (s.InstallationAckToken == s.BindingToken && s.BindingToken != Guid.Empty ? "matched" : "pending") +
                    " / Resume: " + (s.ResumeToken == s.BindingToken && s.BindingToken != Guid.Empty ? "matched" : "pending") + "\n\n" +
                    s.Reason + (current ? "" : "\nSetup changed. Close and reopen Details before confirming.");
                if(s.Input==LobbyInput.PhysicsPreview)
                    view.DetailText.text="Team "+s.Team+" / "+s.Slot+" / "+s.Name+" / "+(s.RightHand?"Right":"Left")+" visual hand\n\n"+
                        coordinator.RacketAdapter.DescribeSlot(s.Slot)+"\n\n"+
                        "Confirmation: local preview only. Installation ACK / remote Resume: unavailable.\n"+
                        "Clock synchronization: unavailable. Calibration ID is Pi-reported metadata.\n"+
                        "Hand must match the Pi's --controller ...:R/L configuration.\n\n"+s.Reason+
                        (current?"":"\nSetup changed. Close and reopen Details before confirming.");
                view.Confirm.interactable = safe && current && s.Stage == LobbyStage.AwaitingConfirmation;
                view.Reject.interactable = view.Confirm.interactable;
            }
            else if (dialog == LobbyDialog.SetupLab)
            {
                bool mock = coordinator.IsMock,network=coordinator.UsesNetworkRackets; view.DialogTitle.text = network?"CONNECT PI UDP RACKET":mock ? "MOCK CONNECTION LAB" : "CONNECTED CONTROLLER SETUP";
                var candidate = Candidate();
                view.LabText.text = network?"Destination: Team "+s.Team+" / "+s.Slot+" / "+(s.RightHand?"Right":"Left")+" hand\n\n"+
                    "Detected racket: "+(candidate?.Label??"none / start pi_node or the Python UDP mock")+"\n"+
                    "Reported ID for this Pi slot: "+coordinator.RacketAdapter.SuggestedId(s.Slot)+"\n\n"+
                    "Assign the racket configured for this exact Pi slot, then review and confirm in Details.\n"+
                    "After confirming all four, Apply Preview Setup. This is local confirmation; no remote ACK or clock proof exists.":
                    "Destination: Team " + s.Team + " / " + s.Slot + " / " + (s.RightHand ? "Right" : "Left") + " hand\n" +
                    "Discovery selection: " + (candidate?.Label ?? "none / discover first") + "\n" +
                    "Reserved identity: " + (s.Identity?.Label ?? "none") + "\n" +
                    "State: " + LobbySlotCard.StageLabel(s.Stage) + " / " + s.Reason + "\n\n" +
                    (mock ? "Mock next step simulates guided identification, installation ACK, calibration or resume.\nConfirmation is a separate action in Details. No Wi-Fi, camera or hardware operation occurs." :
                    "Discover, select a destination and hand, then perform the selected-hand identification gesture.\nA real adapter supplies candidates, installation acknowledgements and valid resume status.");
                view.Discover.interactable = safe && coordinator.Snapshot != null; view.NextCandidate.interactable = candidate != null;
                view.Reserve.interactable = safe && candidate != null && !s.Occupied;
                view.Advance.gameObject.SetActive(!network);
                view.Advance.interactable = safe && mock && !network && s.Occupied && s.Stage != LobbyStage.AwaitingConfirmation;
                Label(view.Discover,network?"Refresh Detected Rackets":"Discover Controllers");
                Label(view.Reserve,network?"Assign This Racket":"Reserve Candidate");
                view.FixtureControls.SetActive(mock&&!network);
                foreach (var button in view.Fixtures) button.interactable = safe && mock&&!network;
            }
            else
            {
                view.DialogTitle.text = "REASSIGN / " + s.Slot;
                var target = coordinator.Snapshot?.At((PlayerSlot)(targetIndex + 1));
                view.TargetText.text = "Source: " + s.Slot + " / " + s.Name + "\n\nDestination: " + (target?.Slot.ToString() ?? "unavailable") +
                    " / Team " + (target?.Team.ToString() ?? "?") + " / " + (target?.Occupied == true ? "occupied" : "empty") +
                    "\n\nChoose the destination explicitly. Occupied slots, full teams and duplicate identities are rejected.\nMock controllers must repeat identification and confirmation. No score is transferred.";
                view.ConfirmReassign.interactable = safe && current && s.Occupied;
            }
        }
        private static void Label(Button button,string text)
        { var label=button.GetComponentInChildren<TMP_Text>(true);if(label!=null&&label.text!=text)label.text=text; }
        private void SubmitReviewed(LobbyCommandKind kind)
        {
            if (coordinator.Submit(kind, reviewedRevision: reviewedRevision, reviewedToken: reviewedToken)) Back();
        }
        public void Back()
        {
            if (!isActiveAndEnabled) return;
            if (DialogOpen)
            {
                view.Dialog.SetActive(false); view.Body.interactable = true; view.Body.blocksRaycasts = true;
                EventSystem.current.SetSelectedGameObject(view.Cards[(int)coordinator.SelectedSlot - 1].Details.gameObject);
            }
            else coordinator.Shell.ShowScreen(ShellScreen.Start);
        }
        private void OnDestroy() { if (coordinator != null && coordinator.Shell != null) coordinator.Shell.BackAtLobbyRequested -= Back; }
    }
}
