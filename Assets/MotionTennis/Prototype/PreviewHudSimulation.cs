using System;
using System.Collections.Generic;
using System.Linq;

namespace MotionTennis.Presentation
{
    public enum HudFixture { Ready, ServeToss, ServeTiming, SecondServe, Rally, Deuce, Advantage, TieBreak, Fault, Let, TechnicalPause, PointTeamA, GoodTiming, TooEarly, TooLate, Practice, Disconnected, Stale, TrackingLost }
    // Scripted, deterministic local time and poses. This is not tennis physics or authoritative rules.
    public sealed class PreviewHudSimulation
    {
        public HudFixture Fixture { get; private set; }
        public double Seconds { get; private set; }
        private ulong generation = 1, feedbackSequence;
        private long lastSwingCycle = -1;
        private TimingFeedback pendingTiming;
        private double feedbackAt;
        private PresentationFrame cached;
        private PlayerSlot servingSlot = PlayerSlot.A1;
        private uint servingAttempt = 1;
        public void Select(HudFixture fixture)
        {
            Fixture = fixture; Seconds = 0; lastSwingCycle = -1; pendingTiming = null; generation++; cached = null;
            servingSlot = fixture == HudFixture.SecondServe ? PlayerSlot.B1 : PlayerSlot.A1;
            servingAttempt = fixture == HudFixture.SecondServe ? 2u : 1u;
        }
        public void Advance(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (Fixture != HudFixture.Practice && Fixture != HudFixture.ServeToss && Fixture != HudFixture.ServeTiming) return;
            Seconds += seconds; generation++; cached = null;
            if (Fixture == HudFixture.ServeToss && Seconds >= .35) Fixture = HudFixture.ServeTiming;
        }
        public bool HandleInput(PlayerSlot slot, Guid session)
        {
            var server = servingSlot;
            if ((Fixture == HudFixture.Ready || Fixture == HudFixture.SecondServe) && slot == server)
            { Fixture = HudFixture.ServeToss; Seconds = 0; pendingTiming = null; generation++; cached = null; return true; }
            if (Fixture == HudFixture.ServeToss || Fixture == HudFixture.ServeTiming)
            {
                if (slot != servingSlot) return false;
                SetTiming(slot, Seconds - 1.25, session); Fixture = HudFixture.Rally; generation++; cached = null; return true;
            }
            if (Fixture != HudFixture.Practice || slot != PlayerSlot.A1) return false;
            long cycle = (long)Math.Floor(Seconds / 3);
            if (cycle == lastSwingCycle) return false;
            lastSwingCycle = cycle; SetTiming(slot, Seconds - (cycle * 3 + 1.8), session); generation++; cached = null; return true;
        }
        private void SetTiming(PlayerSlot slot, double error, Guid session)
        {
            var result = Math.Abs(error) <= .15 ? TimingResult.GoodTiming : error < 0 ? TimingResult.TooEarly : TimingResult.TooLate;
            pendingTiming = new TimingFeedback(new VisualEventKey(session, 1, 900000 + ++feedbackSequence, 1000), slot, result); feedbackAt = Seconds;
        }
        public PresentationFrame GetFrame(IReadOnlyList<PlayerBinding> roster, uint rosterRevision)
        {
            if (cached != null) return cached;
            var basis = MockMatchProvider.CreateFixture(MockFixture.Ready, roster, rosterRevision).Snapshot;
            bool ready = Fixture == HudFixture.Ready || Fixture == HudFixture.SecondServe;
            bool paused = Fixture == HudFixture.TechnicalPause;
            var score = new ScoreState(Fixture == HudFixture.Deuce ? PointScore.Forty : Fixture == HudFixture.Advantage ? PointScore.Advantage :
                Fixture == HudFixture.PointTeamA ? PointScore.Fifteen : PointScore.Love,
                Fixture == HudFixture.Deuce || Fixture == HudFixture.Advantage ? PointScore.Forty : PointScore.Love,
                Fixture == HudFixture.TieBreak ? 6u : 0u, Fixture == HudFixture.TieBreak ? 6u : 0u, 0, 0,
                Fixture == HudFixture.TieBreak, Fixture == HudFixture.TieBreak ? 9ul : 0ul, Fixture == HudFixture.TieBreak ? 8ul : 0ul, Array.Empty<CompletedSet>());
            var server = servingSlot;
            var servePhase = ready ? ServePhase.Ready : Fixture == HudFixture.ServeToss || Fixture == HudFixture.ServeTiming ? ServePhase.Toss :
                Fixture == HudFixture.Fault ? ServePhase.Fault : Fixture == HudFixture.Let ? ServePhase.Let : ServePhase.Rally;
            var serve = new ServeState(servePhase, server, server == PlayerSlot.A1 ? PlayerSlot.B1 : PlayerSlot.A1, ServiceSide.Deuce,
                servingAttempt, false, Fixture == HudFixture.Let, ready ? 0ul : 1ul,
                basis.Serve.ServiceOrder, basis.Serve.ReceivingOrder, 0, PlayerSlot.A1);
            var serverPosition = basis.Avatars.First(a => a.Slot == server).PositionM;
            PracticeSample practice = null; var ball = new WorldVector(serverPosition.X, 1.1f, serverPosition.Z);
            if (!ready) ball = new WorldVector(.6f, 2.3f, 1.5f);
            if (Fixture == HudFixture.ServeToss || Fixture == HudFixture.ServeTiming)
                ball = new WorldVector(serverPosition.X, 1.1f + (float)(Math.Sin(Math.Min(1, Seconds / 1.5) * Math.PI) * 2.6), serverPosition.Z);
            if (Fixture == HudFixture.Practice)
            {
                double start = Math.Floor(Seconds / 3) * 3, local = Seconds - start;
                var contact = new WorldVector(-2.5f, 1.1f, 10); var landing = new WorldVector(2.2f, .08f, -6);
                practice = new PracticeSample(Seconds, start + 1.8, PlayerSlot.A1, contact, landing);
                ball = local <= 1.8 ? Arc(new WorldVector(.8f, 1.2f, -7), contact, local / 1.8, 2.4) : Arc(contact, landing, (local - 1.8) / 1.2, 2.1);
            }
            ulong batch = 10000 + (ulong)Fixture * 1000000 + generation, tick = (ulong)(Seconds * 200);
            var rally = new RallyState(1, null, null, 0, Fixture == HudFixture.Let, false, 0, 0, 0, Fixture == HudFixture.PointTeamA ? Team.A : (Team?)null);
            var snapshot = new MatchSnapshot(basis.GameSessionId, batch, tick, 5000, basis.Configuration,
                new BallState(ball, new WorldVector(0, 0, 0), basis.Ball.RadiusM, 1), basis.Avatars, serve, rally, score,
                true, ready ? MatchPhase.Ready : paused ? MatchPhase.Paused : MatchPhase.Playing, null, 1, tick * 5000, basis.PiReferenceSessionId, 1);
            var events = new List<VisualEvent>();
            RuleEventKind? kind = Fixture == HudFixture.Fault ? RuleEventKind.ServeFault : Fixture == HudFixture.Let ? RuleEventKind.ServeLet :
                Fixture == HudFixture.PointTeamA ? RuleEventKind.PointAwarded : paused ? RuleEventKind.TechnicalPause : (RuleEventKind?)null;
            if (kind.HasValue) events.Add(new VisualEvent(new VisualEventKey(snapshot.GameSessionId, 1, batch, 8), kind.Value,
                1, server, Fixture == HudFixture.PointTeamA ? Team.A : (Team?)null, false, 0, tick, serve.Attempt));
            var statuses = Enumerable.Range(1, 4).Select(i => new SlotHudStatus((PlayerSlot)i,
                i == 1 && Fixture == HudFixture.Disconnected ? InputHealth.Disconnected : i == 1 && Fixture == HudFixture.Stale ? InputHealth.Stale :
                i == 1 && Fixture == HudFixture.TrackingLost ? InputHealth.TrackingLost : InputHealth.Ready, "Keyboard preview")).ToArray();
            var timings = new List<TimingFeedback>();
            if (Fixture == HudFixture.GoodTiming || Fixture == HudFixture.TooEarly || Fixture == HudFixture.TooLate)
                timings.Add(new TimingFeedback(new VisualEventKey(snapshot.GameSessionId, 1, batch, 1000), PlayerSlot.A1,
                    Fixture == HudFixture.GoodTiming ? TimingResult.GoodTiming : Fixture == HudFixture.TooEarly ? TimingResult.TooEarly : TimingResult.TooLate));
            if (pendingTiming != null && Seconds - feedbackAt <= 1.4) timings.Add(pendingTiming);
            var hud = new HudProjection(Fixture.ToString(), statuses, timings, practice, paused ? "Technical pause / input unavailable. No point awarded." : "");
            return cached = new PresentationFrame(snapshot, 1, batch, events, hud);
        }
        private static WorldVector Arc(WorldVector a, WorldVector b, double t, double height)
        {
            t = Math.Max(0, Math.Min(1, t));
            return new WorldVector((float)(a.X + (b.X - a.X) * t), (float)(a.Y + (b.Y - a.Y) * t + Math.Sin(t * Math.PI) * height), (float)(a.Z + (b.Z - a.Z) * t));
        }
    }
}
