using System;
using NUnit.Framework;

namespace MotionTennis.Presentation.Tests
{
    public sealed class HudPresentationTests
    {
        [TestCase(HudFixture.Ready, "0 : 0")]
        [TestCase(HudFixture.Rally, "0 : 0")]
        [TestCase(HudFixture.Deuce, "Deuce")]
        [TestCase(HudFixture.Advantage, "AD : 40")]
        [TestCase(HudFixture.TieBreak, "9 : 8")]
        public void ScoreFormattingOnlyProjectsProviderValues(HudFixture fixture, string expected)
        {
            var source = new PreviewHudSimulation(); source.Select(fixture); var frame = source.GetFrame(null, 1);
            Assert.That(HudText.Score(frame.Snapshot, frame.Hud), Does.Contain(expected));
            Assert.That(frame.Snapshot.Winner, Is.Null);
            if (fixture == HudFixture.TieBreak) Assert.That(HudText.Score(frame.Snapshot, frame.Hud), Does.Not.Contain("Deuce"));
        }
        [Test]
        public void TimingAndTennisEventsStaySeparateAndRepeatedPublicationsNeverReplay()
        {
            var source = new PreviewHudSimulation(); var buffer = new HudFeedbackBuffer();
            source.Select(HudFixture.GoodTiming); var timing = source.GetFrame(null, 1);
            buffer.Present(timing, 0); buffer.Present(timing, .2);
            Assert.That(buffer.AcceptedEvents, Is.EqualTo(1)); Assert.That(buffer.TeamAText, Does.Contain("Good Timing")); Assert.That(buffer.TeamBText, Is.Empty);
            Assert.That(buffer.PointText, Is.Empty); Assert.That(timing.Snapshot.Score.PointsA, Is.EqualTo(PointScore.Love));
            buffer.Present(timing, 2); Assert.That(buffer.TeamAText, Is.Empty); Assert.That(buffer.AcceptedEvents, Is.EqualTo(1));
            source.Select(HudFixture.PointTeamA); var point = source.GetFrame(null, 1);
            buffer.Present(point, 3); buffer.Present(point, 3.2);
            Assert.That(buffer.PointText, Is.EqualTo("Point Team A")); Assert.That(buffer.TeamAText, Is.Empty);
            Assert.That(buffer.AcceptedEvents, Is.EqualTo(2));
        }
        [TestCase(HudFixture.Fault, "Fault")]
        [TestCase(HudFixture.Let, "Let")]
        public void ServeEventsDoNotAwardPoints(HudFixture fixture, string text)
        {
            var source = new PreviewHudSimulation(); source.Select(fixture); var frame = source.GetFrame(null, 1);
            var buffer = new HudFeedbackBuffer(); buffer.Present(frame, 0);
            Assert.That(buffer.PointText, Is.EqualTo(text)); Assert.That(frame.Snapshot.Score.PointsA, Is.EqualTo(PointScore.Love));
            Assert.That(frame.Snapshot.Score.PointsB, Is.EqualTo(PointScore.Love));
        }
        [Test]
        public void PracticeCuesAndTimingUseExplicitSimulationTimeWithoutScoring()
        {
            var source = new PreviewHudSimulation(); source.Select(HudFixture.Practice);
            var first = source.GetFrame(null, 1); source.Advance(1.8); var contact = source.GetFrame(null, 1);
            Assert.That(first.Hud.Practice.SimulationSeconds, Is.Zero); Assert.That(contact.Hud.Practice.SimulationSeconds, Is.EqualTo(1.8).Within(.0001));
            Assert.That(contact.Hud.Practice.Approach, Is.Zero.Within(.0001));
            Assert.That(source.GetFrame(null, 1), Is.SameAs(contact), "No new source time means no cue animation.");
            Assert.That(source.HandleInput(PlayerSlot.A2, contact.Snapshot.GameSessionId), Is.False);
            Assert.That(source.HandleInput(PlayerSlot.A1, contact.Snapshot.GameSessionId), Is.True);
            var result = source.GetFrame(null, 1);
            Assert.That(result.Hud.TimingEvents[0].Result, Is.EqualTo(TimingResult.GoodTiming));
            Assert.That(result.OrderedEvents.Count, Is.Zero); Assert.That(result.Snapshot.Score.PointsA, Is.EqualTo(PointScore.Love));
            Assert.That(source.HandleInput(PlayerSlot.A1, contact.Snapshot.GameSessionId), Is.False, "One outcome per practice cycle.");
        }
        [Test]
        public void OnlyTheConfiguredServerCanStartTossAndSecondServeIdentitySurvives()
        {
            var source = new PreviewHudSimulation(); source.Select(HudFixture.SecondServe); var ready = source.GetFrame(null, 1);
            Assert.That(source.HandleInput(PlayerSlot.A1, ready.Snapshot.GameSessionId), Is.False);
            Assert.That(source.HandleInput(PlayerSlot.B1, ready.Snapshot.GameSessionId), Is.True);
            source.Advance(1.25); var toss = source.GetFrame(null, 1);
            Assert.That(toss.Snapshot.Serve.ServerSlot, Is.EqualTo(PlayerSlot.B1)); Assert.That(toss.Snapshot.Serve.Attempt, Is.EqualTo(2));
            Assert.That(source.HandleInput(PlayerSlot.B1, ready.Snapshot.GameSessionId), Is.True);
            Assert.That(source.GetFrame(null, 1).Snapshot.Score.PointsA, Is.EqualTo(PointScore.Love));
        }
        [Test]
        public void UnknownMeasurementsAreNotHealthyZeroes()
        {
            Assert.That(HudText.Measurement(null, " ms"), Is.EqualTo("Unavailable"));
            Assert.That(HudText.Measurement(float.NaN, "%"), Is.EqualTo("Unavailable"));
            Assert.That(HudText.Measurement(0, "%"), Is.EqualTo("0%"), "An actual reported empty battery differs from unavailable data.");
        }
    }
}
