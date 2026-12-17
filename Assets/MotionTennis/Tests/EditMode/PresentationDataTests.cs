using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace MotionTennis.Presentation.Tests
{
    public sealed class PresentationDataTests
    {
        [TestCase(MockFixture.Ready, MatchPhase.Ready)]
        [TestCase(MockFixture.Rally, MatchPhase.Playing)]
        [TestCase(MockFixture.Paused, MatchPhase.Paused)]
        [TestCase(MockFixture.EndChange, MatchPhase.Playing)]
        [TestCase(MockFixture.Finished, MatchPhase.Finished)]
        public void FixturesProvideCompleteFrozenMatchState(MockFixture fixture, MatchPhase phase)
        {
            var frame = MockMatchProvider.CreateFixture(fixture);
            var snapshot = frame.Snapshot;
            Assert.That(snapshot.Phase, Is.EqualTo(phase));
            Assert.That(snapshot.Configuration.Players.Count, Is.EqualTo(4));
            Assert.That(snapshot.Avatars.Count, Is.EqualTo(4));
            Assert.That(snapshot.Configuration.Rules, Is.Not.Null);
            Assert.That(snapshot.Ball, Is.Not.Null);
            Assert.That(snapshot.Serve.ServiceOrder.Count, Is.EqualTo(4));
            Assert.That(snapshot.Rally, Is.Not.Null);
            Assert.That(snapshot.Score, Is.Not.Null);
            Assert.That(snapshot.GameSessionId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(snapshot.PiReferenceSessionId, Is.Not.EqualTo(Guid.Empty));
            Assert.Throws<NotSupportedException>(() => ((IList<AvatarState>)snapshot.Avatars).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<PlayerBinding>)snapshot.Configuration.Players).Clear());
        }

        [Test]
        public void EndChangePreservesPlayerAndControllerIdentities()
        {
            var before = MockMatchProvider.CreateFixture(MockFixture.Ready).Snapshot;
            var after = MockMatchProvider.CreateFixture(MockFixture.EndChange).Snapshot;
            Assert.That(after.TeamANearEnd, Is.Not.EqualTo(before.TeamANearEnd));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(after.Configuration.Players[i].Slot, Is.EqualTo(before.Configuration.Players[i].Slot));
                Assert.That(after.Configuration.Players[i].ControllerSessionId, Is.EqualTo(before.Configuration.Players[i].ControllerSessionId));
                Assert.That(after.Avatars[i].PositionM.Z, Is.EqualTo(-before.Avatars[i].PositionM.Z));
            }
        }

        [Test]
        public void FrameRejectsReorderedAndUncorrelatedVisualEvents()
        {
            var frame = MockMatchProvider.CreateFixture(MockFixture.Finished);
            var events = new List<VisualEvent>(frame.OrderedEvents);
            events.Reverse();
            Assert.Throws<ArgumentException>(() => new PresentationFrame(frame.Snapshot, frame.WriterEpoch, frame.BatchId, events));
            Assert.Throws<ArgumentException>(() => new PresentationFrame(frame.Snapshot, frame.WriterEpoch + 1, frame.BatchId, frame.OrderedEvents));
        }

        [Test]
        public void RepeatedPublicationRetainsEventIdentity()
        {
            var first = MockMatchProvider.CreateFixture(MockFixture.Finished);
            var repeated = MockMatchProvider.CreateFixture(MockFixture.Finished);
            var history = new VisualEventHistory();
            foreach (var item in first.OrderedEvents) Assert.That(history.TryRemember(item.Key), Is.True);
            foreach (var item in repeated.OrderedEvents) Assert.That(history.TryRemember(item.Key), Is.False);
        }
    }
}
