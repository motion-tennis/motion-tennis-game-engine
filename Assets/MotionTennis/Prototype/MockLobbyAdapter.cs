using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // This deterministic setup model is deliberately mock-only; no transport, gesture matching or Pi registry.
    public sealed class MockLobbyModel
    {
        private readonly LobbySlot[] slots = new LobbySlot[4];
        private readonly List<LobbyCandidate> candidates = new List<LobbyCandidate>();
        private ulong revision;
        private int tokenSequence;
        private uint keyboardSequence = 500;
        public LobbySnapshot Snapshot { get; private set; }
        public MockLobbyModel() { Clear(); }
        private Guid Token() => Guid.Parse("6bd29140-cdd7-4c0a-a539-" + (++tokenSequence).ToString("000000000000"));
        private void Publish(string notice) => Snapshot = new LobbySnapshot(++revision, slots, candidates, true, notice);
        private void Clear()
        {
            candidates.Clear();
            for (int i = 0; i < 4; i++) slots[i] = new LobbySlot((PlayerSlot)(i + 1));
            Publish("Local Preview / add four keyboard players, or open the explicitly labeled Mock setup lab.");
        }
        public static LobbyCandidate MockIdentity(uint id, uint person) => new LobbyCandidate("Mock Controller " + id,
            id, Guid.Parse("6bd29140-cdd7-4c0a-a539-" + id.ToString("000000000000")),
            Guid.Parse("6bd29140-cdd7-4c0a-a539-000000009999"), person);
        public bool Submit(LobbyCommand command, bool safeToEdit, out string reason)
        {
            reason = string.Empty;
            if (!safeToEdit) { reason = "Pause the preview before editing assignments."; return false; }
            if (command.ExpectedRevision != Snapshot.Revision) { reason = "Setup changed. Review the current binding before retrying."; return false; }
            int index = (int)command.Slot - 1;
            if (index < 0 || index > 3) { reason = "Choose an explicit team and slot."; return false; }
            var slot = slots[index];
            switch (command.Kind)
            {
                case LobbyCommandKind.Discover:
                    candidates.Clear();
                    // Intentionally out of order. Discovery never selects a destination or assigns a team.
                    candidates.Add(MockIdentity(203, 3)); candidates.Add(MockIdentity(201, 1));
                    candidates.Add(MockIdentity(204, 4)); candidates.Add(MockIdentity(202, 2));
                    Publish("MOCK discovery: four candidates. Select a slot and candidate explicitly."); return true;
                case LobbyCommandKind.AddKeyboard:
                    if (!DestinationFree(command.Slot, out reason)) return false;
                    uint localIdentity = ++keyboardSequence;
                    var local = MockIdentity(localIdentity, localIdentity);
                    slots[index] = new LobbySlot(slot.Slot, "Player " + slot.Slot, slot.RightHand, LobbyInput.Keyboard,
                        LobbyStage.Ready, local, reason: "Ready / LOCAL KEYBOARD / key " + PlayerSlotView.KeyFor(slot.Slot));
                    Publish("Local keyboard assigned to " + slot.Slot + ". One keyboard may drive all four distinct slot keys."); return true;
                case LobbyCommandKind.ReserveCandidate:
                    var candidate = candidates.FirstOrDefault(c => c.ControllerId == command.CandidateControllerId);
                    if (candidate == null) { reason = "Select a discovered Mock candidate."; return false; }
                    return Reserve(command.Slot, candidate, out reason);
                case LobbyCommandKind.ChangeHand:
                    if (!slot.Occupied) slots[index] = new LobbySlot(slot.Slot, rightHand: !slot.RightHand);
                    else if (slot.Input == LobbyInput.Keyboard) slots[index] = new LobbySlot(slot.Slot, slot.Name, !slot.RightHand,
                        slot.Input, LobbyStage.Ready, slot.Identity, reason: "Ready / LOCAL KEYBOARD / key " + PlayerSlotView.KeyFor(slot.Slot));
                    else slots[index] = Pending(slot, slot.Slot, !slot.RightHand, "Hand changed. Repeat Mock identification and confirmation.");
                    Publish("Hand changed in safe setup. A new preview roster will not carry the old score."); return true;
                case LobbyCommandKind.Reassign:
                    if (!slot.Occupied) { reason = "Select an occupied source slot."; return false; }
                    if (!DestinationFree(command.Destination, out reason)) return false;
                    int target = (int)command.Destination - 1;
                    slots[target] = slot.Input == LobbyInput.Keyboard ? new LobbySlot(command.Destination, slot.Name,
                        slot.RightHand, LobbyInput.Keyboard, LobbyStage.Ready, slot.Identity,
                        reason: "Ready / LOCAL KEYBOARD / key " + PlayerSlotView.KeyFor(command.Destination)) :
                        Pending(slot, command.Destination, slot.RightHand, "Reassigned explicitly. Revalidate the binding.");
                    slots[index] = new LobbySlot(command.Slot);
                    Publish("Explicit reassignment completed. No score or live association is transferred."); return true;
                case LobbyCommandKind.Retry:
                    if (!slot.Occupied || slot.Input == LobbyInput.Keyboard) { reason = "No Mock controller binding needs retry."; return false; }
                    slots[index] = Pending(slot, slot.Slot, slot.RightHand, "Reserved slot retained. Revalidate identity and confirmation.");
                    Publish("MOCK reconnect/retry: " + slot.Slot + " remains reserved and unready."); return true;
                case LobbyCommandKind.Confirm:
                case LobbyCommandKind.Reject:
                    if (slot.Stage != LobbyStage.AwaitingConfirmation || command.BindingToken != slot.BindingToken)
                    { reason = "No matching confirmation candidate is pending."; return false; }
                    slots[index] = Copy(slot, command.Kind == LobbyCommandKind.Confirm ? LobbyStage.AwaitingInstallAck : LobbyStage.Error,
                        confirmed: command.Kind == LobbyCommandKind.Confirm,
                        reason: command.Kind == LobbyCommandKind.Confirm ? "Awaiting Mock installation acknowledgement." : "Mock confirmation rejected. Retry or reassign.");
                    Publish(command.Kind == LobbyCommandKind.Confirm ? "MOCK confirmation accepted; the slot is still unready." : "MOCK confirmation rejected; no association activated."); return true;
                case LobbyCommandKind.AdvanceMockStep:
                    return Advance(slot, out reason);
                default: reason = "Unsupported lobby command."; return false;
            }
        }
        private bool DestinationFree(PlayerSlot destination, out string reason)
        {
            reason = string.Empty; int i = (int)destination - 1;
            if (i < 0 || i > 3) { reason = "Choose an explicit destination slot."; return false; }
            if (!slots[i].Occupied) return true;
            var team = i < 2 ? Team.A : Team.B;
            reason = slots.Count(s => s.Team == team && s.Occupied) == 2 ? "Team " + team + " is full." : destination + " is occupied.";
            return false;
        }
        public bool Reserve(PlayerSlot destination, LobbyCandidate candidate, out string reason)
        {
            if (!DestinationFree(destination, out reason)) return false;
            var duplicate = slots.FirstOrDefault(s => s.Occupied && s.Identity.ControllerId == candidate.ControllerId);
            if (duplicate != null) { reason = "Controller already reserved by " + duplicate.Slot + "."; return false; }
            duplicate = slots.FirstOrDefault(s => s.Occupied && s.Identity.PersonId == candidate.PersonId && s.Identity.TrackingSession == candidate.TrackingSession);
            if (duplicate != null) { reason = "Person already reserved by " + duplicate.Slot + "."; return false; }
            var old = slots[(int)destination - 1];
            slots[(int)destination - 1] = new LobbySlot(destination, "Player " + destination, old.RightHand,
                LobbyInput.MockController, LobbyStage.Connecting, candidate, Token(), associationVersion: 1,
                reason: "Mock connecting. Next: guided identification.");
            Publish("MOCK candidate reserved for the explicitly chosen " + destination + "."); return true;
        }
        private LobbySlot Pending(LobbySlot slot, PlayerSlot destination, bool rightHand, string reason) =>
            new LobbySlot(destination, slot.Name, rightHand, slot.Input, LobbyStage.Connecting, slot.Identity,
                Token(), associationVersion: slot.AssociationVersion + 1, reason: reason);
        private static LobbySlot Copy(LobbySlot s, LobbyStage stage, bool? confirmed = null, Guid? ack = null,
            Guid? resume = null, bool? calibrated = null, bool? clock = null, string reason = "") =>
            new LobbySlot(s.Slot, s.Name, s.RightHand, s.Input, stage, s.Identity, s.BindingToken,
                ack ?? s.InstallationAckToken, resume ?? s.ResumeToken, s.AssociationVersion,
                calibrated == true ? 1u : s.CalibrationId, confirmed ?? s.Confirmed,
                calibrated ?? s.CalibrationValid, clock ?? s.ClockValid, reason);
        private bool Advance(LobbySlot s, out string reason)
        {
            reason = string.Empty; LobbySlot next;
            switch (s.Stage)
            {
                case LobbyStage.Connecting: next = Copy(s, LobbyStage.Candidate, reason: "Mock gesture identified a candidate person. Review next."); break;
                case LobbyStage.Candidate: next = Copy(s, LobbyStage.AwaitingConfirmation, reason: "Open Details and explicitly confirm or reject the binding."); break;
                case LobbyStage.AwaitingInstallAck: return ApplyMockAcknowledgement(s.Slot, s.BindingToken, out reason);
                case LobbyStage.Calibrating: next = Copy(s, LobbyStage.AwaitingResume, calibrated: true, clock: true, reason: "Mock calibration/clocks valid. Await matching resume barrier."); break;
                case LobbyStage.AwaitingResume: return ApplyMockResume(s.Slot, s.BindingToken, out reason);
                default: reason = "Mock step unavailable. Explicit confirmation is required before installation."; return false;
            }
            slots[(int)s.Slot - 1] = next; Publish("MOCK step: " + next.Stage + ". No hardware operation occurred."); return true;
        }
        public bool ApplyMockAcknowledgement(PlayerSlot key, Guid token, out string reason)
        {
            var s = Snapshot.At(key); reason = "Stale or unconfirmed installation ACK rejected.";
            if (s == null || s.Stage != LobbyStage.AwaitingInstallAck || !s.Confirmed || token != s.BindingToken) return false;
            slots[(int)key - 1] = Copy(s, LobbyStage.Calibrating, ack: token, reason: "Mock installation ACK accepted. Calibration and clocks are pending.");
            Publish("MOCK ACK accepted; slot remains unready."); reason = string.Empty; return true;
        }
        public bool ApplyMockResume(PlayerSlot key, Guid token, out string reason)
        {
            var s = Snapshot.At(key); reason = "Stale or invalid resume barrier rejected.";
            if (s == null || s.Stage != LobbyStage.AwaitingResume || !s.Confirmed || s.InstallationAckToken != token ||
                s.BindingToken != token || !s.CalibrationValid || !s.ClockValid) return false;
            slots[(int)key - 1] = Copy(s, LobbyStage.Ready, resume: token, reason: "Ready / MOCK ACK + calibration + resume");
            Publish("MOCK readiness barrier accepted. This is not real hardware readiness."); reason = string.Empty; return true;
        }
        public void Disconnect(PlayerSlot key)
        {
            var s = Snapshot.At(key); if (s == null || !s.Occupied) return;
            var pending = Pending(s, key, s.RightHand, "Mock disconnected. Slot reserved; reconnect requires revalidation.");
            slots[(int)key - 1] = Copy(pending, LobbyStage.Disconnected, reason: pending.Reason);
            Publish("MOCK disconnect: reserved identity and team preserved.");
        }
        private void Do(LobbyCommandKind kind, PlayerSlot key, uint controller = 0)
        {
            var s = Snapshot.At(key);
            if (!Submit(new LobbyCommand(kind, key, Snapshot.Revision, s.BindingToken, candidateControllerId: controller), true, out var reason))
                throw new InvalidOperationException(reason);
        }
        public void SelectFixture(LobbyFixture fixture)
        {
            Clear();
            if (fixture == LobbyFixture.FourReady || fixture == LobbyFixture.ThreeReady)
            {
                for (int i = 1; i <= (fixture == LobbyFixture.FourReady ? 4 : 3); i++) Do(LobbyCommandKind.AddKeyboard, (PlayerSlot)i);
            }
            else
            {
                foreach (var key in new[] { PlayerSlot.A2, PlayerSlot.B1 }) Do(LobbyCommandKind.AddKeyboard, key);
                if (fixture != LobbyFixture.Duplicate) Do(LobbyCommandKind.AddKeyboard, PlayerSlot.B2);
                Do(LobbyCommandKind.Discover, PlayerSlot.A1); Do(LobbyCommandKind.ReserveCandidate, PlayerSlot.A1, 201);
                if (fixture != LobbyFixture.Workflow)
                {
                    Do(LobbyCommandKind.AdvanceMockStep, PlayerSlot.A1); Do(LobbyCommandKind.AdvanceMockStep, PlayerSlot.A1);
                    Do(fixture == LobbyFixture.RejectedConfirmation ? LobbyCommandKind.Reject : LobbyCommandKind.Confirm, PlayerSlot.A1);
                    if (fixture != LobbyFixture.RejectedConfirmation)
                    {
                        for (int i = 0; i < 3; i++) Do(LobbyCommandKind.AdvanceMockStep, PlayerSlot.A1);
                        if (fixture == LobbyFixture.Duplicate)
                        {
                            Reserve(PlayerSlot.B2, candidates.First(c => c.ControllerId == 201), out var duplicateReason);
                            Publish("MOCK rejected duplicate: " + duplicateReason);
                        }
                        if (fixture == LobbyFixture.Disconnect || fixture == LobbyFixture.Reconnect) Disconnect(PlayerSlot.A1);
                        if (fixture == LobbyFixture.Reconnect) Do(LobbyCommandKind.Retry, PlayerSlot.A1);
                    }
                }
            }
            Publish("MOCK fixture / " + fixture + ". " + Snapshot.Notice);
        }
    }
    public sealed class MockLobbyAdapter : MonoBehaviour, ILobbyStatusControlAdapter
    {
        private MockLobbyModel model;
        public MockLobbyModel Model => model ?? (model = new MockLobbyModel());
        public bool IsMock => true;
        public string DisplayName => "Local Preview / keyboard and explicitly Mock setup";
        public string UnavailableReason => string.Empty;
        public bool TryGetSnapshot(out LobbySnapshot snapshot) { snapshot = Model.Snapshot; return true; }
        public bool Submit(LobbyCommand command, out string reason) => Model.Submit(command, true, out reason);
    }
}
