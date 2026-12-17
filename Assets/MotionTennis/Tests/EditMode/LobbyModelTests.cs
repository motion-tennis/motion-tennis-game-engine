using System;
using System.Linq;
using NUnit.Framework;

namespace MotionTennis.Presentation.Tests
{
    public sealed class LobbyModelTests
    {
        private static void Submit(MockLobbyModel model, LobbyCommandKind kind, PlayerSlot slot,
            PlayerSlot destination = default, uint candidate = 0)
        {
            Assert.That(model.Submit(new LobbyCommand(kind, slot, model.Snapshot.Revision,
                model.Snapshot.At(slot).BindingToken, destination, candidate), true, out var reason), Is.True, reason);
        }
        [Test]
        public void ThreeKeyboardPlayersNeverStartDoublesAndFourUseDistinctKeysOnOneKeyboard()
        {
            var m = new MockLobbyModel(); m.SelectFixture(LobbyFixture.ThreeReady);
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, false), Does.StartWith("B2:"));
            Submit(m, LobbyCommandKind.AddKeyboard, PlayerSlot.B2);
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, false), Is.Empty);
            Assert.That(m.Snapshot.Slots.Select(s => PlayerSlotView.KeyFor(s.Slot)).Distinct().Count(), Is.EqualTo(4));
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, true), Does.Contain("real controller"));
        }
        [Test]
        public void DiscoveryDoesNotChooseTeamAndDuplicateControllerPersonOccupiedSlotAndFullTeamAreRejected()
        {
            var m = new MockLobbyModel(); Submit(m, LobbyCommandKind.Discover, PlayerSlot.A1);
            Assert.That(m.Snapshot.Slots.All(s => !s.Occupied), Is.True);
            Assert.That(m.Reserve(PlayerSlot.B2, m.Snapshot.Candidates[0], out _), Is.True);
            Assert.That(m.Snapshot.At(PlayerSlot.B2).Team, Is.EqualTo(Team.B));
            Assert.That(m.Reserve(PlayerSlot.A1, m.Snapshot.Candidates[0], out var reason), Is.False); Assert.That(reason, Does.Contain("Controller"));
            var identity = m.Snapshot.Candidates[0];
            var duplicatePerson = new LobbyCandidate("Mock duplicate person", 900, Guid.NewGuid(), identity.TrackingSession, identity.PersonId);
            Assert.That(m.Reserve(PlayerSlot.A1, duplicatePerson, out reason), Is.False); Assert.That(reason, Does.Contain("Person"));
            Assert.That(m.Reserve(PlayerSlot.B2, m.Snapshot.Candidates[1], out reason), Is.False); Assert.That(reason, Does.Contain("occupied"));
            Submit(m, LobbyCommandKind.AddKeyboard, PlayerSlot.B1);
            Assert.That(m.Reserve(PlayerSlot.B2, m.Snapshot.Candidates[1], out reason), Is.False); Assert.That(reason, Does.Contain("full"));
            Assert.That(m.Snapshot.At(PlayerSlot.A1).Occupied, Is.False);
        }
        [Test]
        public void ConfirmRequiresSeparateMatchingAckCalibrationAndResumeAndRejectLeavesUnready()
        {
            var m = new MockLobbyModel(); m.SelectFixture(LobbyFixture.Workflow);
            Submit(m, LobbyCommandKind.AdvanceMockStep, PlayerSlot.A1); Submit(m, LobbyCommandKind.AdvanceMockStep, PlayerSlot.A1);
            var s = m.Snapshot.At(PlayerSlot.A1);
            Assert.That(s.Stage, Is.EqualTo(LobbyStage.AwaitingConfirmation));
            Assert.That(m.ApplyMockAcknowledgement(s.Slot, s.BindingToken, out _), Is.False);
            Submit(m, LobbyCommandKind.Confirm, s.Slot);
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, false), Is.Not.Empty);
            Submit(m, LobbyCommandKind.AdvanceMockStep, s.Slot);
            Assert.That(m.Snapshot.At(s.Slot).Stage, Is.EqualTo(LobbyStage.Calibrating));
            Assert.That(m.ApplyMockResume(s.Slot, s.BindingToken, out _), Is.False);
            Submit(m, LobbyCommandKind.AdvanceMockStep, s.Slot);
            Assert.That(m.Snapshot.At(s.Slot).Stage, Is.EqualTo(LobbyStage.AwaitingResume));
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, false), Is.Not.Empty);
            Submit(m, LobbyCommandKind.AdvanceMockStep, s.Slot);
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, false), Is.Empty);
            m.SelectFixture(LobbyFixture.RejectedConfirmation);
            Assert.That(m.Snapshot.At(PlayerSlot.A1).Stage, Is.EqualTo(LobbyStage.Error));
            Assert.That(LobbyReadiness.FirstUnmet(m.Snapshot, false), Is.Not.Empty);
        }
        [Test]
        public void ReconnectKeepsReservedIdentityAndRejectsOldAcknowledgements()
        {
            var m = new MockLobbyModel(); m.SelectFixture(LobbyFixture.Disconnect); var before = m.Snapshot.At(PlayerSlot.A1);
            Assert.That(before.Stage, Is.EqualTo(LobbyStage.Disconnected));
            Submit(m, LobbyCommandKind.Retry, PlayerSlot.A1); var after = m.Snapshot.At(PlayerSlot.A1);
            Assert.That(after.Identity, Is.SameAs(before.Identity)); Assert.That(after.Slot, Is.EqualTo(before.Slot));
            Assert.That(after.BindingToken, Is.Not.EqualTo(before.BindingToken)); Assert.That(after.HasValidBarriers, Is.False);
            Assert.That(m.ApplyMockAcknowledgement(after.Slot, before.BindingToken, out _), Is.False);
            Assert.That(m.ApplyMockResume(after.Slot, before.BindingToken, out _), Is.False);
            Assert.That(m.Reserve(PlayerSlot.B2, after.Identity, out _), Is.False);
        }
        [Test]
        public void SafeReassignmentIsExplicitAndHandChangesInvalidateMockBarriers()
        {
            var m = new MockLobbyModel(); Submit(m, LobbyCommandKind.AddKeyboard, PlayerSlot.A1);
            var original = m.Snapshot;
            var change = new LobbyCommand(LobbyCommandKind.ChangeHand, PlayerSlot.A1, original.Revision);
            Assert.That(m.Submit(change, false, out _), Is.False);
            Assert.That(m.Snapshot, Is.SameAs(original));
            Submit(m, LobbyCommandKind.Reassign, PlayerSlot.A1, PlayerSlot.B1);
            Assert.That(m.Snapshot.At(PlayerSlot.A1).Occupied, Is.False);
            Assert.That(m.Snapshot.At(PlayerSlot.B1).Input, Is.EqualTo(LobbyInput.Keyboard));
            Assert.That(PlayerSlotView.KeyFor(m.Snapshot.At(PlayerSlot.B1).Slot), Is.EqualTo("K"));
            Submit(m, LobbyCommandKind.AddKeyboard, PlayerSlot.A1);
            Assert.That(m.Snapshot.Slots.Where(s => s.Occupied).Select(s => s.Identity.ControllerId).Distinct().Count(), Is.EqualTo(2),
                "Filling a keyboard slot vacated by reassignment must create a distinct local identity.");
            m.SelectFixture(LobbyFixture.Disconnect); Submit(m, LobbyCommandKind.ChangeHand, PlayerSlot.A1);
            Assert.That(m.Snapshot.At(PlayerSlot.A1).Stage, Is.EqualTo(LobbyStage.Connecting));
            Assert.That(m.Snapshot.At(PlayerSlot.A1).HasValidBarriers, Is.False);
        }
        [Test]
        public void PublishedSnapshotsStayImmutableAndStaleUiConfirmationIsRejected()
        {
            var m = new MockLobbyModel(); var before = m.Snapshot; Submit(m, LobbyCommandKind.AddKeyboard, PlayerSlot.A1);
            Assert.That(before.At(PlayerSlot.A1).Occupied, Is.False);
            Assert.That(m.Submit(new LobbyCommand(LobbyCommandKind.ChangeHand, PlayerSlot.A1, before.Revision), true, out var reason), Is.False);
            Assert.That(reason, Does.Contain("Setup changed"));
        }
        [Test]
        public void ARealReadyLabelWithoutBarrierEvidenceCannotPassReadiness()
        {
            var m = new MockLobbyModel(); m.SelectFixture(LobbyFixture.FourReady);
            var fake = m.Snapshot.Slots.Select(s => new LobbySlot(s.Slot, s.Name, s.RightHand,
                LobbyInput.RealController, LobbyStage.Ready, s.Identity)).ToArray();
            var state = new LobbySnapshot(1, fake, Array.Empty<LobbyCandidate>(), true, "Synthetic real-adapter status");
            Assert.That(LobbyReadiness.FirstUnmet(state, true), Does.Contain("matching installation ACK"));
            Assert.That(LobbyReadiness.MatchesCommittedRoster(state, MockMatchProvider.CreateFixture(MockFixture.Ready).Snapshot), Is.False);
        }
        [TestCase(LobbyFixture.FourReady, true)]
        [TestCase(LobbyFixture.ThreeReady, false)]
        [TestCase(LobbyFixture.Duplicate, false)]
        [TestCase(LobbyFixture.RejectedConfirmation, false)]
        [TestCase(LobbyFixture.Disconnect, false)]
        [TestCase(LobbyFixture.Reconnect, false)]
        [TestCase(LobbyFixture.Workflow, false)]
        public void RequiredMockFixturesReportHonestReadiness(LobbyFixture fixture, bool ready)
        {
            var m = new MockLobbyModel(); m.SelectFixture(fixture);
            Assert.That(string.IsNullOrEmpty(LobbyReadiness.FirstUnmet(m.Snapshot, false)), Is.EqualTo(ready));
            Assert.That(m.Snapshot.Notice, Does.StartWith("MOCK fixture"));
        }
    }
}
