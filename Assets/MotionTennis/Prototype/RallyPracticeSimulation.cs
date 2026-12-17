using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotionTennis.Presentation
{
    public enum PracticePhase { Ready, Toss, Rally, Resetting }
    public enum PracticeOutcome
    {
        Tossed, TossCancelled, AttemptedMiss, GoodTiming, TooEarly, TooLate,
        OutOfReach, NotEligible, Cooldown, NoSwing, Net, Out, SecondBounce, FloorBounce
    }
    public readonly struct PracticeFeedback
    {
        public readonly double Seconds;
        public readonly PlayerSlot Slot;
        public readonly PracticeOutcome Outcome;
        public readonly Vector3 Position;
        public PracticeFeedback(double seconds, PlayerSlot slot, PracticeOutcome outcome, Vector3 position = default)
        { Seconds = seconds; Slot = slot; Outcome = outcome; Position = position; }
    }

    // Isolated sandbox: no network, production state store, Unity physics or animation callbacks.
    // Vector3 values below are canonical RH coordinates, NOT Unity transform coordinates.
    public sealed class RallyPracticeSimulation
    {
        private const double Epsilon = 1e-9;
        private readonly RallyPracticeSettings settings;
        private readonly Vector3[] positions = new Vector3[4], velocities = new Vector3[4], targets = new Vector3[4];
        private readonly Vector3[] stepStart = new Vector3[4], stepEnd = new Vector3[4], endVelocity = new Vector3[4];
        private readonly bool[] held = new bool[4];
        private readonly double[] nextPress = new double[4];
        private readonly List<Edge> inputs = new List<Edge>();
        private readonly List<PracticeFeedback> feedback = new List<PracticeFeedback>();
        private readonly double[] lastSwing = { -100, -100, -100, -100 };
        private readonly bool[] lastSwingOverhead = new bool[4], lastSwingToss = new bool[4];
        private long sequence;
        private double cursor, stepStartTime, resetAt;
        private Opportunity opportunity;
        private bool firstReturn, strokeAttempted;
        private int bounces;
        private Vector3 ball, ballVelocity;

        private readonly struct Edge
        {
            public readonly PlayerSlot Slot;
            public readonly double Time;
            public readonly bool Down;
            public readonly long Sequence;
            public Edge(PlayerSlot slot, double time, bool down, long sequence)
            { Slot = slot; Time = time; Down = down; Sequence = sequence; }
        }
        private sealed class Opportunity
        {
            public PlayerSlot Owner;
            public double Time;
            public Vector3 Position, Landing;
            public bool Serve, Reached, Closed, Claimed;
            public bool Pending;
        }
        private enum Event { None, Input, Contact, Deadline, Floor, Net, Reset }
        public double StepSeconds => settings.TickDurationUs / 1000000.0;
        public double Seconds => Tick * StepSeconds;
        public ulong Tick { get; private set; }
        public PracticePhase Phase { get; private set; }
        public Vector3 BallPosition => ball;
        public Vector3 BallVelocity => ballVelocity;
        public PlayerSlot Server => settings.Server;
        public PlayerSlot FirstReceiver => settings.FirstReceiver;
        public PlayerSlot? LastHitter { get; private set; }
        public Team? LastBounceTeam { get; private set; }
        public uint BounceCount => (uint)bounces;
        public ulong BounceId { get; private set; }
        public ulong RallyId { get; private set; } = 1;
        public ulong TossId { get; private set; }
        public ulong ContactId { get; private set; }
        public bool StrokeAttempted => strokeAttempted;
        public bool FirstReturnPending => firstReturn;
        public int SuccessfulReturns { get; private set; }
        public int RejectedOldInputs { get; private set; }
        public string Notice { get; private set; } = "Server: press once to toss, release, then time the second press. F1: reset / F2: HUD fixtures.";
        public PlayerSlot? EligibleSlot => opportunity != null && !opportunity.Closed ? opportunity.Owner : (PlayerSlot?)null;
        public double? ContactSeconds => opportunity != null && !opportunity.Closed ? opportunity.Time : (double?)null;
        public Vector3 ContactPosition => opportunity?.Position ?? ball;
        public Vector3 LandingPosition => opportunity?.Landing ?? ball;
        public Vector3 Position(PlayerSlot slot) => positions[Index(slot)];
        public Vector3 Velocity(PlayerSlot slot) => velocities[Index(slot)];
        public Vector3 Target(PlayerSlot slot) => targets[Index(slot)];
        public double LastSwingSeconds(PlayerSlot slot) => lastSwing[Index(slot)];
        public bool LastSwingWasOverhead(PlayerSlot slot) => lastSwingOverhead[Index(slot)];
        public bool LastSwingWasToss(PlayerSlot slot) => lastSwingToss[Index(slot)];

        public RallyPracticeSimulation(RallyPracticeSettings value)
        {
            settings = value ?? throw new ArgumentNullException(nameof(value));
            settings.ValidateSettings();
            for (int i = 0; i < 4; i++) positions[i] = targets[i] = Home((PlayerSlot)(i + 1));
            Ready();
        }
        private static int Index(PlayerSlot slot)
        {
            int i = (int)slot - 1;
            if (i < 0 || i > 3) throw new ArgumentOutOfRangeException(nameof(slot));
            return i;
        }
        private static float Side(PlayerSlot slot) => (int)slot <= 2 ? 1 : -1;
        private static PlayerSlot Partner(PlayerSlot slot) => (PlayerSlot)(((int)slot - 1 ^ 1) + 1);
        private Vector3 Home(PlayerSlot slot) => Clamp(slot, new Vector3(((int)slot % 2 == 1 ? -1 : 1) * settings.CoverSpread,
            0, Side(slot) * (slot == Server || slot == FirstReceiver ? settings.AimDepth : settings.CoverDepth)));
        private Vector3 Clamp(PlayerSlot slot, Vector3 p)
        {
            float x = settings.CourtArt.DoublesWidth / 2 - settings.MovementMargin;
            float z = settings.CourtArt.CourtLength / 2 - settings.MovementMargin;
            return new Vector3(Mathf.Clamp(p.x, -x, x), 0,
                Side(slot) * Mathf.Clamp(p.z * Side(slot), settings.MinimumNetDistance, z));
        }

        // Timestamp is already relative to this simulation's origin, in Input System time.
        public bool Enqueue(PlayerSlot slot, double seconds, bool down)
        {
            Index(slot);
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < Seconds - Epsilon)
            { RejectedOldInputs++; return false; }
            inputs.Add(new Edge(slot, Math.Max(Seconds, seconds), down, sequence++));
            inputs.Sort((a, b) => { int c = a.Time.CompareTo(b.Time); return c != 0 ? c : a.Sequence.CompareTo(b.Sequence); });
            return true;
        }
        // A held key at diagnostic reset must be released before it can create an attempt.
        public void BlockUntilRelease(PlayerSlot slot) => held[Index(slot)] = true;
        // A technical pause retires unprocessed keyboard edges, without resetting the rally,
        // accepted contacts, cooldowns or the fixed-step simulation clock.
        public void ClearPendingInput()
        { inputs.Clear(); Array.Clear(held, 0, held.Length); }
        public List<PracticeFeedback> DrainFeedback()
        { var result = new List<PracticeFeedback>(feedback); feedback.Clear(); return result; }
        public int AdvanceTo(double seconds, int maximumSteps = 100000)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < Seconds - Epsilon)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            int count = 0;
            while ((Tick + 1) * StepSeconds <= seconds + Epsilon && count < maximumSteps) { Step(); count++; }
            return count; // Preserve excess time; never discard ticks to keep up with rendering.
        }
        private void Step()
        {
            stepStartTime = Seconds; cursor = stepStartTime;
            double end = (Tick + 1) * StepSeconds;
            float dt = (float)StepSeconds;
            for (int i = 0; i < 4; i++)
            {
                stepStart[i] = positions[i];
                Vector3 delta = targets[i] - positions[i];
                float speed = Mathf.Min(settings.RunSpeed, Mathf.Sqrt(2 * settings.Acceleration * delta.magnitude));
                Vector3 desired = delta.sqrMagnitude < .000001f ? Vector3.zero : delta.normalized * speed;
                endVelocity[i] = Vector3.MoveTowards(velocities[i], desired, settings.Acceleration * dt);
                stepEnd[i] = Clamp((PlayerSlot)(i + 1), positions[i] + (velocities[i] + endVelocity[i]) * (.5f * dt));
            }
            // Split each fixed tick at input and collision timestamps. Player motion remains one
            // fixed integration per tick, unaffected by input count or render-frame subdivisions.
            while (true)
            {
                double at = end; Event kind = Event.None;
                if (inputs.Count > 0) Choose(ref at, ref kind, inputs[0].Time, Event.Input, end);
                if (opportunity != null && !opportunity.Closed)
                {
                    if (!opportunity.Reached) Choose(ref at, ref kind, opportunity.Time, Event.Contact, end);
                    Choose(ref at, ref kind, opportunity.Time + settings.LateWindow + 1e-7, Event.Deadline, end);
                }
                if (Phase == PracticePhase.Toss || Phase == PracticePhase.Rally)
                {
                    double floor = DownwardCrossing(ball.y, ballVelocity.y, settings.BallRadius);
                    if (!double.IsInfinity(floor)) Choose(ref at, ref kind, cursor + floor, Event.Floor, end);
                    if (Math.Abs(ballVelocity.z) > .00001 && ball.z * ballVelocity.z < 0)
                        Choose(ref at, ref kind, cursor - ball.z / ballVelocity.z, Event.Net, end);
                }
                if (Phase == PracticePhase.Resetting) Choose(ref at, ref kind, resetAt, Event.Reset, end);
                IntegrateBall(at - cursor); cursor = at;
                if (kind == Event.None) break;
                switch (kind)
                {
                    case Event.Input: var edge = inputs[0]; inputs.RemoveAt(0); Press(edge); break;
                    case Event.Contact:
                        opportunity.Reached = true;
                        if (opportunity.Pending) TryContact();
                        break;
                    case Event.Deadline:
                        opportunity.Closed = true;
                        EndRally(Phase == PracticePhase.Toss ? strokeAttempted ? PracticeOutcome.AttemptedMiss : PracticeOutcome.TossCancelled : PracticeOutcome.NoSwing,
                            opportunity.Owner);
                        break;
                    case Event.Floor:
                        ball.y = settings.BallRadius + .0001f;
                        if (Phase == PracticePhase.Toss)
                            EndRally(strokeAttempted ? PracticeOutcome.AttemptedMiss : PracticeOutcome.TossCancelled, Server);
                        else
                        {
                            bounces++; BounceId++; LastBounceTeam = ball.z >= 0 ? Team.A : Team.B;
                            ballVelocity.y = Mathf.Abs(ballVelocity.y) * settings.BounceRestitution;
                            Emit(LastHitter ?? Server,PracticeOutcome.FloorBounce);
                            if (bounces >= 2) EndRally(PracticeOutcome.SecondBounce, opportunity?.Owner ?? Server);
                            // No hit follows automatically from a bounce.
                        }
                        break;
                    case Event.Net:
                        ball.z = ballVelocity.z > 0 ? .0001f : -.0001f;
                        if (Mathf.Abs(ball.x) <= settings.CourtArt.NetSpan / 2 &&
                            ball.y <= settings.CourtArt.NetCenterHeight + settings.BallRadius)
                            EndRally(PracticeOutcome.Net, LastHitter ?? Server);
                        break;
                    case Event.Reset: RallyId++; Ready(); break;
                }
            }
            for (int i = 0; i < 4; i++) { positions[i] = stepEnd[i]; velocities[i] = endVelocity[i]; }
            if (Phase == PracticePhase.Ready) ball = positions[Index(Server)] + Vector3.up * settings.ContactHeight;
            if (Phase == PracticePhase.Rally && (Mathf.Abs(ball.x) > settings.CourtArt.DoublesWidth / 2 + 1 ||
                Mathf.Abs(ball.z) > settings.CourtArt.CourtLength / 2 + 1)) EndRally(PracticeOutcome.Out, LastHitter ?? Server);
            Tick++;
        }
        private void Choose(ref double at, ref Event kind, double candidate, Event candidateKind, double end)
        {
            if (candidate < cursor - Epsilon || candidate > end + Epsilon) return;
            // Inputs win equal-time ties; stable sequence order preserves simultaneous teammate presses.
            if (kind == Event.None || candidate < at - Epsilon) { at = Math.Max(cursor, Math.Min(end, candidate)); kind = candidateKind; }
        }
        private Vector3 PositionAt(PlayerSlot slot) => Vector3.Lerp(stepStart[Index(slot)], stepEnd[Index(slot)],
            Mathf.Clamp01((float)((cursor - stepStartTime) / StepSeconds)));
        private void IntegrateBall(double seconds)
        {
            if (Phase != PracticePhase.Toss && Phase != PracticePhase.Rally) return;
            float dt = (float)seconds;
            ball += ballVelocity * dt + Vector3.down * (.5f * settings.Gravity * dt * dt);
            ballVelocity.y -= settings.Gravity * dt;
        }
        private double DownwardCrossing(float y, float vy, float height)
        {
            double discriminant = vy * (double)vy + 2 * settings.Gravity * (y - height);
            if (discriminant < 0) return double.PositiveInfinity;
            double t = (vy + Math.Sqrt(discriminant)) / settings.Gravity;
            return t > Epsilon ? t : double.PositiveInfinity;
        }
        private void Press(Edge edge)
        {
            int i = Index(edge.Slot);
            if (!edge.Down)
            { held[i] = false; nextPress[i] = Math.Max(nextPress[i], edge.Time + settings.ReleaseRearmDelay); return; }
            if (held[i]) return;
            held[i] = true;
            if (edge.Time + Epsilon < nextPress[i]) { Emit(edge.Slot, PracticeOutcome.Cooldown); return; }
            nextPress[i] = edge.Time + settings.Cooldown;
            lastSwing[i] = cursor;
            lastSwingOverhead[i] = Phase == PracticePhase.Toss && edge.Slot == Server;
            lastSwingToss[i] = Phase == PracticePhase.Ready && edge.Slot == Server;
            if (Phase == PracticePhase.Ready)
            {
                if (edge.Slot != Server) { Emit(edge.Slot, PracticeOutcome.NotEligible); return; }
                if (Vector3.Distance(PositionAt(Server), Home(Server)) > .4f)
                { Notice = "Server returning to starting position. Release and press again."; return; }
                ball = PositionAt(Server) + Vector3.up * settings.ContactHeight;
                ballVelocity = Vector3.up * settings.TossSpeed;
                Phase = PracticePhase.Toss; TossId++; strokeAttempted = false;
                double when = DownwardCrossing(ball.y, ballVelocity.y, settings.OverheadContactHeight);
                opportunity = new Opportunity { Owner = Server, Time = cursor + when, Serve = true,
                    Position = new Vector3(ball.x, settings.OverheadContactHeight, ball.z), Landing = new Vector3(ball.x, 0, ball.z) };
                Emit(Server, PracticeOutcome.Tossed); return;
            }
            if (Phase == PracticePhase.Toss && edge.Slot == Server) strokeAttempted = true;
            if (opportunity == null || edge.Slot != opportunity.Owner)
            { Emit(edge.Slot, PracticeOutcome.NotEligible); return; }
            double error = edge.Time - opportunity.Time;
            if (error < -settings.EarlyWindow - Epsilon) { Emit(edge.Slot, PracticeOutcome.TooEarly); return; }
            if (error > settings.LateWindow + Epsilon) { Emit(edge.Slot, PracticeOutcome.TooLate); return; }
            if (opportunity.Closed || opportunity.Claimed || opportunity.Pending) return;
            if (edge.Time < opportunity.Time) opportunity.Pending = true;
            else TryContact();
        }
        private void TryContact()
        {
            var contact = opportunity;
            contact.Claimed = true; contact.Pending = false;
            Vector3 offset = ball - PositionAt(contact.Owner); offset.y = 0;
            if (offset.magnitude > settings.Reach + settings.BallRadius || ball.y < settings.MinimumReachHeight ||
                ball.y > settings.MaximumReachHeight)
            {
                contact.Closed = true;
                if (contact.Serve) EndRally(PracticeOutcome.AttemptedMiss, contact.Owner);
                else EndRally(PracticeOutcome.OutOfReach, contact.Owner);
                return;
            }
            contact.Closed = true; ContactId++; SuccessfulReturns++; LastHitter = contact.Owner;
            Emit(contact.Owner, PracticeOutcome.GoodTiming);
            bool serve = contact.Serve;
            if (!serve) firstReturn = false;
            Phase = PracticePhase.Rally; bounces = 0; LastBounceTeam = null;
            float side = -Side(contact.Owner);
            // Alternating aim lanes make both partners move and take turns without any automatic hit.
            PlayerSlot preferred = serve ? FirstReceiver : (PlayerSlot)((side > 0 ? 1 : 3) + (int)(ContactId / 2 % 2));
            Vector3 receiver = positions[Index(preferred)];
            float naturalX = Mathf.Clamp(-ball.x * .7f, -settings.CoverSpread, settings.CoverSpread);
            Vector3 goal = new Vector3(Mathf.Lerp(naturalX, receiver.x, settings.ReturnAssistance),
                settings.ContactHeight, side * settings.AimDepth);
            Launch(goal, serve ? (PlayerSlot?)FirstReceiver : null);
            if (serve) firstReturn = true;
        }
        private void Launch(Vector3 goal, PlayerSlot? forcedReceiver)
        {
            Vector3 flat = goal - ball; flat.y = 0;
            double flight = Math.Max(settings.MinimumFlightSeconds, flat.magnitude / settings.ReturnSpeed * (1 + .35 * settings.ReturnAssistance));
            // A generous arc plus aimed landing/contact location is explicit preview assistance.
            double minimumVy = Math.Sqrt(2 * settings.Gravity * settings.MinimumArcRise);
            double minimumFlight = (minimumVy + Math.Sqrt(minimumVy * minimumVy + 2 * settings.Gravity * (ball.y - goal.y))) / settings.Gravity;
            flight = Math.Max(flight, minimumFlight);
            ballVelocity = new Vector3((goal.x - ball.x) / (float)flight,
                (float)((goal.y - ball.y) / flight + .5 * settings.Gravity * flight), (goal.z - ball.z) / (float)flight);
            var candidates = goal.z > 0 ? new[] { PlayerSlot.A1, PlayerSlot.A2 } : new[] { PlayerSlot.B1, PlayerSlot.B2 };
            PlayerSlot owner = forcedReceiver ?? candidates[0];
            if (!forcedReceiver.HasValue && Cost(candidates[1], goal, flight) + .05 < Cost(owner, goal, flight)) owner = candidates[1];
            double floor = DownwardCrossing(ball.y, ballVelocity.y, settings.BallRadius);
            Vector3 landing = ball + ballVelocity * (float)floor + Vector3.down * (.5f * settings.Gravity * (float)(floor * floor));
            landing.y = settings.BallRadius;
            opportunity = new Opportunity { Owner = owner, Time = cursor + flight, Position = goal, Landing = landing };
            SetCoverage(owner, goal); // Ownership stays fixed until a return/reset, never per camera/frame.
        }
        private double Cost(PlayerSlot slot, Vector3 point, double seconds)
        {
            float distance = Vector3.Distance(positions[Index(slot)], Clamp(slot, point));
            double travel = distance / settings.RunSpeed + settings.RunSpeed / settings.Acceleration * .5;
            return travel + Math.Max(0, travel - seconds) * 4;
        }
        private void SetCoverage(PlayerSlot owner, Vector3 point)
        {
            for (int i = 0; i < 4; i++) targets[i] = Home((PlayerSlot)(i + 1));
            targets[Index(owner)] = Clamp(owner, point);
            targets[Index(Partner(owner))] = Clamp(Partner(owner), new Vector3(
                point.x <= 0 ? settings.CoverSpread : -settings.CoverSpread, 0, Side(owner) * settings.CoverDepth));
        }
        private void Ready()
        {
            Phase = PracticePhase.Ready; opportunity = null; bounces = 0; firstReturn = false; strokeAttempted = false;
            LastHitter = null; LastBounceTeam = null; ballVelocity = Vector3.zero;
            for (int i = 0; i < 4; i++) targets[i] = Home((PlayerSlot)(i + 1));
            ball = positions[Index(Server)] + Vector3.up * settings.ContactHeight;
        }
        private void EndRally(PracticeOutcome outcome, PlayerSlot slot)
        {
            if (Phase == PracticePhase.Resetting) return;
            Phase = PracticePhase.Resetting; resetAt = cursor + settings.ResetDelay; ballVelocity = Vector3.zero;
            if (opportunity != null) opportunity.Closed = true;
            for (int i = 0; i < 4; i++) targets[i] = Home((PlayerSlot)(i + 1));
            Emit(slot, outcome);
        }
        private void Emit(PlayerSlot slot, PracticeOutcome outcome)
        {
            feedback.Add(new PracticeFeedback(cursor, slot, outcome,ball));
            if (outcome == PracticeOutcome.FloorBounce) return; // Visual bounce metadata only.
            string text = outcome == PracticeOutcome.Tossed ? "Toss / release and time the overhead strike" :
                outcome == PracticeOutcome.TossCancelled ? "Toss cancelled / no overhead attempt" :
                outcome == PracticeOutcome.AttemptedMiss ? "Attempted serve missed / rally resets" :
                outcome == PracticeOutcome.GoodTiming ? "Good Timing / preview return" :
                outcome == PracticeOutcome.OutOfReach ? "Out of reach / rally resets" :
                outcome == PracticeOutcome.NotEligible ? "Not the assigned hitter / active contact is reserved" :
                outcome == PracticeOutcome.Cooldown ? "Cooldown / release, then press again" :
                outcome == PracticeOutcome.NoSwing ? "No swing / rally resets" :
                outcome == PracticeOutcome.TooEarly ? "Too Early" : outcome == PracticeOutcome.TooLate ? "Too Late" : outcome + " / rally resets";
            Notice = slot + " / " + text + ". No match points. F1: reset / F2: HUD fixtures.";
        }

        // Explicit diagnostic fixture, never an opponent and never enabled silently in normal play.
        public void SeedIncoming(Vector3 contact)
        {
            if (Tick != 0 || inputs.Count != 0) throw new InvalidOperationException("Seed only a fresh diagnostic simulation.");
            cursor = 0; Phase = PracticePhase.Rally; ball = new Vector3(.5f, 1.2f, contact.z > 0 ? -8 : 8);
            Launch(contact, null); Notice = "DIAGNOSTIC / one seeded incoming ball, no computer opponent.";
        }
    }
}
