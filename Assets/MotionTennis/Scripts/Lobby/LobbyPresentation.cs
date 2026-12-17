using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MotionTennis.Presentation
{
    // Internal UI projection and commands, not a second association protocol or registry.
    public enum LobbyStage { Empty, Connecting, Candidate, AwaitingConfirmation, AwaitingInstallAck, Calibrating, AwaitingResume, Ready, Disconnected, Error }
    public enum LobbyInput { None, Keyboard, MockController, RealController, PhysicsPreview }
    public enum LobbyCommandKind { AddKeyboard, Discover, ReserveCandidate, AdvanceMockStep, Confirm, Reject, ChangeHand, Reassign, Retry, InstallRoster, ReleaseReservation }
    public enum LobbyFixture { FourReady, ThreeReady, Duplicate, RejectedConfirmation, Disconnect, Reconnect, Workflow }

    public sealed class LobbyCandidate
    {
        public string Label { get; }
        public uint ControllerId { get; }
        public Guid BootSession { get; }
        public Guid TrackingSession { get; }
        public uint PersonId { get; }
        public LobbyCandidate(string label, uint controller, Guid boot, Guid tracking, uint person)
        { Label = label; ControllerId = controller; BootSession = boot; TrackingSession = tracking; PersonId = person; }
    }
    public sealed class LobbySlot
    {
        public PlayerSlot Slot { get; }
        public Team Team => (int)Slot <= 2 ? Team.A : Team.B;
        public string Name { get; }
        public bool RightHand { get; }
        public LobbyInput Input { get; }
        public LobbyStage Stage { get; }
        public LobbyCandidate Identity { get; }
        public Guid BindingToken { get; }
        public Guid InstallationAckToken { get; }
        public Guid ResumeToken { get; }
        public uint AssociationVersion { get; }
        public uint CalibrationId { get; }
        public bool Confirmed { get; }
        public bool CalibrationValid { get; }
        public bool ClockValid { get; }
        // Local operator review + live UDP input. Never interchangeable with real ACK/clock barriers.
        public bool LocalPreviewEvidence { get; }
        public bool HasLocalPreviewEvidence => Input == LobbyInput.PhysicsPreview && LocalPreviewEvidence && Confirmed &&
            Identity != null && Identity.ControllerId > 0 && BindingToken != Guid.Empty && AssociationVersion > 0 && CalibrationId > 0;
        public string Reason { get; }
        public bool Occupied => Input != LobbyInput.None;
        public LobbySlot(PlayerSlot slot, string name = "Waiting for player", bool rightHand = true,
            LobbyInput input = LobbyInput.None, LobbyStage stage = LobbyStage.Empty, LobbyCandidate identity = null,
            Guid bindingToken = default, Guid ackToken = default, Guid resumeToken = default,
            uint associationVersion = 0, uint calibrationId = 0, bool confirmed = false,
            bool calibrationValid = false, bool clockValid = false, string reason = "Add a player to this slot.", bool localPreviewEvidence = false)
        {
            Slot = slot; Name = name; RightHand = rightHand; Input = input; Stage = stage; Identity = identity;
            BindingToken = bindingToken; InstallationAckToken = ackToken; ResumeToken = resumeToken;
            AssociationVersion = associationVersion; CalibrationId = calibrationId; Confirmed = confirmed;
            CalibrationValid = calibrationValid; ClockValid = clockValid; Reason = reason;
            LocalPreviewEvidence = localPreviewEvidence;
        }
        public bool HasValidBarriers => Confirmed && Identity != null && Identity.ControllerId != 0 &&
            Identity.PersonId != 0 && Identity.BootSession != Guid.Empty && Identity.TrackingSession != Guid.Empty &&
            BindingToken != Guid.Empty && InstallationAckToken == BindingToken && ResumeToken == BindingToken &&
            AssociationVersion > 0 && CalibrationId > 0 && CalibrationValid && ClockValid;
        public PlayerBinding ToPreviewBinding() => new PlayerBinding(Slot, Identity.ControllerId, Identity.BootSession,
            Identity.TrackingSession, Identity.PersonId, (uint)Slot, Math.Max(1u, AssociationVersion),
            Math.Max(1u, CalibrationId), RightHand, (uint)Slot);
    }
    public sealed class LobbySnapshot
    {
        public ulong Revision { get; }
        public ReadOnlyCollection<LobbySlot> Slots { get; }
        public ReadOnlyCollection<LobbyCandidate> Candidates { get; }
        public bool MatchSetupAccepted { get; }
        public Guid GameSessionId { get; }
        public uint RosterRevision { get; }
        public bool CanEditAssignments { get; }
        public string Notice { get; }
        public LobbySnapshot(ulong revision, IEnumerable<LobbySlot> slots, IEnumerable<LobbyCandidate> candidates,
            bool matchSetupAccepted, string notice, Guid session = default, uint rosterRevision = 0, bool canEditAssignments = false)
        {
            Revision = revision; Slots = ReadOnlyCopy.Of(slots); Candidates = ReadOnlyCopy.Of(candidates);
            if (Slots.Any(s => s == null) || Candidates.Any(c => c == null)) throw new ArgumentException("Lobby projections must not contain null entries.");
            MatchSetupAccepted = matchSetupAccepted; Notice = notice; GameSessionId = session; RosterRevision = rosterRevision;
            CanEditAssignments = canEditAssignments;
        }
        public LobbySlot At(PlayerSlot slot) => Slots.FirstOrDefault(s => s.Slot == slot);
    }
    public readonly struct LobbyCommand
    {
        public LobbyCommandKind Kind { get; }
        public PlayerSlot Slot { get; }
        public PlayerSlot Destination { get; }
        public uint CandidateControllerId { get; }
        public ulong ExpectedRevision { get; }
        public Guid BindingToken { get; }
        public LobbyCommand(LobbyCommandKind kind, PlayerSlot slot, ulong revision, Guid token = default,
            PlayerSlot destination = default, uint candidateControllerId = 0)
        { Kind = kind; Slot = slot; ExpectedRevision = revision; BindingToken = token; Destination = destination; CandidateControllerId = candidateControllerId; }
    }
    public interface ILobbyStatusControlAdapter
    {
        bool IsMock { get; }
        string DisplayName { get; }
        string UnavailableReason { get; }
        bool TryGetSnapshot(out LobbySnapshot snapshot);
        // Acceptance means the command was accepted, not that a real slot became ready.
        bool Submit(LobbyCommand command, out string reason);
    }
    public static class LobbyReadiness
    {
        public static string FirstUnmet(LobbySnapshot snapshot, bool requireReal)
        {
            if (snapshot == null) return "Lobby status unavailable.";
            if (snapshot.Slots.Count != 4 || snapshot.Slots.Select(s => s.Slot).Distinct().Count() != 4)
                return "Four unique stable slots are required.";
            var occupied = snapshot.Slots.Where(s => s.Occupied).ToArray();
            if (occupied.Any(s => s.Identity == null)) return "An occupied slot has no identity.";
            if (occupied.GroupBy(s => s.Identity.ControllerId).Any(g => g.Count() > 1)) return "Duplicate controller assignment.";
            if (occupied.GroupBy(s => (s.Identity.TrackingSession, s.Identity.PersonId)).Any(g => g.Count() > 1)) return "Duplicate person assignment.";
            foreach (PlayerSlot key in Enum.GetValues(typeof(PlayerSlot)))
            {
                var slot = snapshot.At(key);
                if (slot == null || !slot.Occupied) return key + ": add a player.";
                if (slot.Stage != LobbyStage.Ready) return key + ": " + slot.Reason;
                if (requireReal && slot.Input != LobbyInput.RealController) return key + ": real controller readiness is required.";
                if ((requireReal || slot.Input != LobbyInput.Keyboard) && !slot.HasValidBarriers &&
                    (requireReal || !slot.HasLocalPreviewEvidence))
                    return key + ": confirmation, matching installation ACK, calibration/clocks and resume are required.";
            }
            return snapshot.MatchSetupAccepted ? string.Empty : "Await accepted match setup.";
        }
        public static bool MatchesCommittedRoster(LobbySnapshot lobby, MatchSnapshot match)
        {
            if (lobby == null || match == null || lobby.GameSessionId != match.GameSessionId ||
                lobby.RosterRevision != match.Configuration.RosterRevision || match.Configuration.Players.Count != 4) return false;
            foreach (var binding in match.Configuration.Players)
            {
                var s = lobby.At(binding.Slot); var id = s?.Identity;
                if (id == null || id.ControllerId != binding.ControllerId || id.BootSession != binding.ControllerSessionId ||
                    id.TrackingSession != binding.TrackingSessionId || id.PersonId != binding.PersonId ||
                    s.RightHand != binding.RightHand || s.AssociationVersion != binding.AssociationVersion || s.CalibrationId != binding.CalibrationId) return false;
            }
            return true;
        }
    }
}
