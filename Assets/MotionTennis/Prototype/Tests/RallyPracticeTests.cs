using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    public sealed class RallyPracticeTests
    {
        private RallyPracticeSettings settings;
        private CourtArtSettings art;
        [SetUp] public void Setup()
        {
            settings = ScriptableObject.CreateInstance<RallyPracticeSettings>();
            art = ScriptableObject.CreateInstance<CourtArtSettings>(); settings.CourtArt = art;
        }
        [TearDown] public void Teardown()
        { UnityEngine.Object.DestroyImmediate(settings); UnityEngine.Object.DestroyImmediate(art); }
        private RallyPracticeSimulation Incoming(Vector3? contact = null)
        {
            var sim = new RallyPracticeSimulation(settings);
            sim.SeedIncoming(contact ?? new Vector3(-settings.CoverSpread, settings.ContactHeight, settings.AimDepth));
            return sim;
        }
        private static void Tap(RallyPracticeSimulation sim, PlayerSlot slot, double at)
        { sim.Enqueue(slot, at, true); sim.Enqueue(slot, at + .025, false); }

        [Test] public void DeliberatePressWithinEarlyWindowCreatesExactlyOneReturn()
        {
            var sim = Incoming(); var owner = sim.EligibleSlot.Value; double contact = sim.ContactSeconds.Value;
            Tap(sim, owner, contact - .05); sim.AdvanceTo(contact + .05);
            Assert.That(sim.SuccessfulReturns, Is.EqualTo(1)); Assert.That(sim.LastHitter, Is.EqualTo(owner));
            Assert.That(sim.DrainFeedback().Count(e => e.Outcome == PracticeOutcome.GoodTiming), Is.EqualTo(1));
        }
        [TestCase(-1)] [TestCase(1)] public void EarlyAndLateExamplesNeverInventAContact(int direction)
        {
            var sim = Incoming(); double contact = sim.ContactSeconds.Value;
            Tap(sim, sim.EligibleSlot.Value, contact + direction * (direction < 0 ? settings.EarlyWindow + .05 : settings.LateWindow + .05));
            sim.AdvanceTo(contact + settings.LateWindow + .2);
            Assert.That(sim.SuccessfulReturns, Is.Zero);
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == (direction < 0 ? PracticeOutcome.TooEarly : PracticeOutcome.TooLate)), Is.True);
        }
        [Test] public void NoPressMeansNoReturn()
        {
            var sim = Incoming(); sim.AdvanceTo(sim.ContactSeconds.Value + settings.LateWindow + .1);
            Assert.That(sim.SuccessfulReturns, Is.Zero);
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == PracticeOutcome.NoSwing), Is.True);
        }
        [Test] public void TechnicalPauseRetiresQueuedPressesWithoutResettingBallClockOrContactOpportunity()
        {
            var sim=Incoming();double contact=sim.ContactSeconds.Value;var slot=sim.EligibleSlot.Value;
            sim.AdvanceTo(contact-.3);ulong tick=sim.Tick,rally=sim.RallyId;var ball=sim.BallPosition;
            Tap(sim,slot,contact-.04);sim.ClearPendingInput();
            Assert.That(sim.Tick,Is.EqualTo(tick));Assert.That(sim.RallyId,Is.EqualTo(rally));
            Assert.That(sim.BallPosition,Is.EqualTo(ball));Assert.That(sim.ContactSeconds,Is.EqualTo(contact));
            sim.AdvanceTo(contact+settings.LateWindow+.05);
            Assert.That(sim.SuccessfulReturns,Is.Zero,"An edge queued before the technical pause must not replay as a hit.");
        }
        [Test] public void HeldKeyAfterTechnicalPauseRequiresReleaseAndANewDeliberatePress()
        {
            var held=Incoming();double contact=held.ContactSeconds.Value;var slot=held.EligibleSlot.Value;
            held.ClearPendingInput();held.BlockUntilRelease(slot);held.Enqueue(slot,contact-.04,true);
            held.AdvanceTo(contact+settings.LateWindow+.05);Assert.That(held.SuccessfulReturns,Is.Zero);
            var fresh=Incoming();fresh.ClearPendingInput();fresh.BlockUntilRelease(slot);
            fresh.Enqueue(slot,contact-.2,false);Tap(fresh,slot,contact-.04);fresh.AdvanceTo(contact+.05);
            Assert.That(fresh.SuccessfulReturns,Is.EqualTo(1));
        }
        [Test] public void CorrectTimingOutsideReachDoesNotReturn()
        {
            settings.RunSpeed = .05f; settings.Acceleration = .1f;
            var sim = Incoming(new Vector3(4.8f, settings.ContactHeight, 2)); double at = sim.ContactSeconds.Value;
            Tap(sim, sim.EligibleSlot.Value, at - .04); sim.AdvanceTo(at + .05);
            Assert.That(sim.SuccessfulReturns, Is.Zero);
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == PracticeOutcome.OutOfReach), Is.True);
        }
        [Test] public void NoneligibleTeammateCannotStealASimultaneousAttempt()
        {
            var sim = Incoming(); var eligible = sim.EligibleSlot.Value;
            var partner = eligible == PlayerSlot.A1 ? PlayerSlot.A2 : PlayerSlot.A1;
            double at = sim.ContactSeconds.Value;
            Tap(sim, partner, at - .05); Tap(sim, eligible, at - .05);
            sim.AdvanceTo(at + .05);
            Assert.That(sim.SuccessfulReturns, Is.EqualTo(1)); Assert.That(sim.LastHitter, Is.EqualTo(eligible));
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == PracticeOutcome.NotEligible && e.Slot == partner), Is.True);
        }
        [Test] public void HeldTossButtonCannotPerformTheOverheadStrike()
        {
            var sim = new RallyPracticeSimulation(settings); sim.Enqueue(settings.Server, .1, true); sim.AdvanceTo(1.7);
            Assert.That(sim.SuccessfulReturns, Is.Zero);
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == PracticeOutcome.TossCancelled), Is.True);
        }
        [Test] public void RepeatedDownWithoutReleaseCannotRearm()
        {
            var sim = Incoming(); var slot = sim.EligibleSlot.Value; double at = sim.ContactSeconds.Value;
            sim.Enqueue(slot, at - settings.EarlyWindow - .1, true);
            for (double t = at - .1; t < at + settings.LateWindow; t += .02) sim.Enqueue(slot, t, true);
            sim.AdvanceTo(at + settings.LateWindow + .1); Assert.That(sim.SuccessfulReturns, Is.Zero);
        }
        [Test] public void SpamHasCooldownAndEachOpportunityAllowsAtMostOneReturn()
        {
            var sim = Incoming(); var slot = sim.EligibleSlot.Value; double at = sim.ContactSeconds.Value;
            for (double t = at - .7; t < at + .3; t += .05) Tap(sim, slot, t);
            sim.AdvanceTo(at + .4);
            Assert.That(sim.SuccessfulReturns, Is.LessThanOrEqualTo(1));
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == PracticeOutcome.Cooldown), Is.True);
        }
        [Test] public void ServerOnlyTwoPressFlowPreservesFirstReceiver()
        {
            var sim = new RallyPracticeSimulation(settings);
            Tap(sim, PlayerSlot.B2, .01); Tap(sim, settings.Server, .1); sim.AdvanceTo(.2);
            Assert.That(sim.Phase, Is.EqualTo(PracticePhase.Toss));
            Assert.That(sim.LastSwingWasToss(settings.Server), Is.True);
            Assert.That(sim.LastSwingWasOverhead(settings.Server), Is.False);
            double at = sim.ContactSeconds.Value; Tap(sim, settings.Server, at - .04); sim.AdvanceTo(at + .03);
            Assert.That(sim.SuccessfulReturns, Is.EqualTo(1)); Assert.That(sim.EligibleSlot, Is.EqualTo(settings.FirstReceiver));
            Assert.That(sim.FirstReturnPending, Is.True);
            Assert.That(sim.LastSwingWasToss(settings.Server), Is.False);
            Assert.That(sim.LastSwingWasOverhead(settings.Server), Is.True, "Visual stroke metadata survives the transition to Rally.");
        }
        [Test] public void AttemptedServeMissIsDifferentFromCancelledToss()
        {
            var sim = new RallyPracticeSimulation(settings); Tap(sim, settings.Server, .1); Tap(sim, settings.Server, .6); sim.AdvanceTo(1.7);
            var events = sim.DrainFeedback();
            Assert.That(events.Any(e => e.Outcome == PracticeOutcome.AttemptedMiss), Is.True);
            Assert.That(events.Any(e => e.Outcome == PracticeOutcome.TossCancelled), Is.False);
        }
        [Test] public void DiagnosticResetRequiresReleaseOfHeldKey()
        {
            var sim = new RallyPracticeSimulation(settings); sim.BlockUntilRelease(settings.Server);
            sim.Enqueue(settings.Server, .1, true); sim.AdvanceTo(.2); Assert.That(sim.Phase, Is.EqualTo(PracticePhase.Ready));
            sim.Enqueue(settings.Server, .3, false); Tap(sim, settings.Server, .5); sim.AdvanceTo(.6);
            Assert.That(sim.Phase, Is.EqualTo(PracticePhase.Toss));
        }
        [Test] public void OwnershipIsStableAndAllTargetsStayOnTheirOwnLegalHalf()
        {
            var sim = Incoming(new Vector3(4, settings.ContactHeight, 8)); var owner = sim.EligibleSlot;
            sim.AdvanceTo(.7); Assert.That(sim.EligibleSlot, Is.EqualTo(owner));
            for (int i = 1; i <= 4; i++)
            {
                var p = sim.Position((PlayerSlot)i); var target = sim.Target((PlayerSlot)i);
                float side = i <= 2 ? 1 : -1;
                Assert.That(p.z * side, Is.GreaterThanOrEqualTo(settings.MinimumNetDistance - .001f));
                Assert.That(Mathf.Abs(target.x), Is.LessThanOrEqualTo(art.DoublesWidth / 2 - settings.MovementMargin));
                Assert.That(sim.Velocity((PlayerSlot)i).magnitude, Is.LessThanOrEqualTo(settings.RunSpeed + .001f));
            }
        }
        [Test] public void MovementUsesBoundedAccelerationWithoutAnInterceptTeleport()
        {
            var sim = Incoming(new Vector3(4, settings.ContactHeight, 8));
            var before = Enumerable.Range(1, 4).Select(n => sim.Position((PlayerSlot)n)).ToArray();
            sim.AdvanceTo(sim.StepSeconds);
            for (int i = 0; i < 4; i++)
            {
                Assert.That(sim.Velocity((PlayerSlot)(i + 1)).magnitude,
                    Is.LessThanOrEqualTo(settings.Acceleration * sim.StepSeconds + .00001));
                Assert.That(Vector3.Distance(before[i], sim.Position((PlayerSlot)(i + 1))),
                    Is.LessThanOrEqualTo(settings.RunSpeed * sim.StepSeconds + .00001));
            }
        }
        [Test] public void APracticeRallyCanReachBothPartnersWithoutAddingAnyAutomaticHits()
        {
            var sim = new RallyPracticeSimulation(settings); Tap(sim, settings.Server, .1); sim.AdvanceTo(.2);
            var hitters = new HashSet<PlayerSlot>();
            for (int contact = 0; contact < 5; contact++)
            {
                var slot = sim.EligibleSlot.Value; double at = sim.ContactSeconds.Value;
                Tap(sim, slot, at - .04); sim.AdvanceTo(at + .02); hitters.Add(sim.LastHitter.Value);
                Assert.That(sim.SuccessfulReturns, Is.EqualTo(contact + 1));
            }
            Assert.That(hitters.Count, Is.EqualTo(4));
        }
        [Test] public void FloorBounceIsIntegratedWithoutAwardingAPointOrAutomaticContact()
        {
            var sim = Incoming(); double at = sim.ContactSeconds.Value;
            sim.AdvanceTo(at + settings.LateWindow + .03);
            Assert.That(sim.BounceId, Is.GreaterThan(0)); Assert.That(sim.SuccessfulReturns, Is.Zero);
        }
        [Test] public void NetCrossingBelowTheConfiguredArtHeightEndsOnlyThePracticeRally()
        {
            settings.MinimumArcRise = .01f; settings.MinimumFlightSeconds = .2f; settings.ReturnSpeed = 100;
            art.NetCenterHeight = 1.5f; art.NetPostHeight = 1.7f;
            var sim = Incoming(); sim.AdvanceTo(1);
            Assert.That(sim.SuccessfulReturns, Is.Zero);
            Assert.That(sim.DrainFeedback().Any(e => e.Outcome == PracticeOutcome.Net), Is.True);
        }
        [TestCase(30)] [TestCase(60)] [TestCase(144)]
        public void InputDeliveryAtDifferentRenderCadencesKeepsTheSameFixedState(int renderRate)
        {
            var expected = Pump(120); var actual = Pump(renderRate);
            Assert.That(actual.Tick, Is.EqualTo(expected.Tick));
            Assert.That(actual.SuccessfulReturns, Is.EqualTo(expected.SuccessfulReturns));
            Assert.That(actual.SuccessfulReturns, Is.EqualTo(1));
            Assert.That(Vector3.Distance(actual.BallPosition, expected.BallPosition), Is.LessThan(.0001f));
            for (int i = 1; i <= 4; i++)
                Assert.That(Vector3.Distance(actual.Position((PlayerSlot)i), expected.Position((PlayerSlot)i)), Is.LessThan(.0001f));
        }
        private RallyPracticeSimulation Pump(int renderRate)
        {
            var sim = Incoming(); var slot = sim.EligibleSlot.Value; double at = sim.ContactSeconds.Value - .047;
            bool down = false, up = false;
            const double end = 2.6;
            for (int frame = 1; ; frame++)
            {
                double now = Math.Min(end, frame / (double)renderRate);
                // Deliver events in this input update BEFORE advancing to its render timestamp.
                if (!down && at <= now) { sim.Enqueue(slot, at, true); down = true; }
                if (!up && at + .023 <= now) { sim.Enqueue(slot, at + .023, false); up = true; }
                sim.AdvanceTo(now); if (now >= end) break;
            }
            return sim;
        }
        [Test] public void OldInputsAreRejectedRatherThanRetimedIntoAHittableWindow()
        {
            var sim = Incoming(); sim.AdvanceTo(.5);
            Assert.That(sim.Enqueue(sim.EligibleSlot.Value, .2, true), Is.False);
            Assert.That(sim.RejectedOldInputs, Is.EqualTo(1));
        }
        [Test] public void PracticeProjectionNeverDisplaysANormalScore()
        {
            var frame = MockMatchProvider.CreateFixture(MockFixture.Rally);
            var hud = new HudProjection("Rally Practice", Array.Empty<SlotHudStatus>(), unscoredPractice: true);
            Assert.That(HudText.Score(frame.Snapshot, hud), Is.EqualTo("RALLY PRACTICE\nNo match score"));
        }
    }
}
