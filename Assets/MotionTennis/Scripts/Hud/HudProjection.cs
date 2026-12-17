using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MotionTennis.Presentation
{
    // Optional presentation metadata, not a wire-contract extension or a second score authority.
    public enum InputHealth { Ready, AwaitingReadiness, Disconnected, Stale, TrackingLost, Unavailable }
    public enum TimingResult { GoodTiming, TooEarly, TooLate }
    public sealed class SlotHudStatus
    {
        public PlayerSlot Slot { get; }
        public InputHealth Health { get; }
        public string InputLabel { get; }
        public float? LatencyMs { get; }
        public float? BatteryPercent { get; }
        public SlotHudStatus(PlayerSlot slot, InputHealth health, string inputLabel, float? latencyMs = null, float? batteryPercent = null)
        { Slot = slot; Health = health; InputLabel = inputLabel; LatencyMs = latencyMs; BatteryPercent = batteryPercent; }
    }
    public sealed class TimingFeedback
    {
        public VisualEventKey Key { get; }
        public PlayerSlot Slot { get; }
        public TimingResult Result { get; }
        public TimingFeedback(VisualEventKey key, PlayerSlot slot, TimingResult result) { Key = key; Slot = slot; Result = result; }
    }
    public sealed class PracticeSample
    {
        public double SimulationSeconds { get; }
        public double ContactSeconds { get; }
        public PlayerSlot ActiveSlot { get; }
        public WorldVector ContactPosition { get; }
        public WorldVector LandingPosition { get; }
        public PracticeSample(double simulationSeconds, double contactSeconds, PlayerSlot activeSlot, WorldVector contact, WorldVector landing)
        { SimulationSeconds = simulationSeconds; ContactSeconds = contactSeconds; ActiveSlot = activeSlot; ContactPosition = contact; LandingPosition = landing; }
        public float Approach => (float)Math.Max(0, Math.Min(1, (ContactSeconds - SimulationSeconds) / .8));
    }
    public sealed class HudProjection
    {
        public string TeamAName { get; }
        public string TeamBName { get; }
        public string Scenario { get; }
        public string Warning { get; }
        public bool UnscoredPractice { get; }
        public string Notice { get; }
        public ReadOnlyCollection<SlotHudStatus> Slots { get; }
        public ReadOnlyCollection<TimingFeedback> TimingEvents { get; }
        public PracticeSample Practice { get; }
        public HudProjection(string scenario, IEnumerable<SlotHudStatus> slots, IEnumerable<TimingFeedback> timing = null,
            PracticeSample practice = null, string warning = "", string teamAName = "Team A", string teamBName = "Team B",
            bool unscoredPractice = false, string notice = "")
        {
            Scenario = scenario; Slots = ReadOnlyCopy.Of(slots); TimingEvents = ReadOnlyCopy.Of(timing ?? Array.Empty<TimingFeedback>());
            Practice = practice; Warning = warning; TeamAName = teamAName; TeamBName = teamBName;
            UnscoredPractice = unscoredPractice; Notice = notice;
        }
        public SlotHudStatus For(PlayerSlot slot) => Slots.FirstOrDefault(s => s.Slot == slot);
    }
    public static class HudText
    {
        public static string Points(ScoreState score, Team team)
        {
            if (score.Tiebreak) return (team == Team.A ? score.TiebreakPointsA : score.TiebreakPointsB).ToString();
            var value = team == Team.A ? score.PointsA : score.PointsB;
            return value == PointScore.Love ? "0" : value == PointScore.Fifteen ? "15" : value == PointScore.Thirty ? "30" : value == PointScore.Forty ? "40" : "AD";
        }
        public static string Score(MatchSnapshot snapshot, HudProjection hud)
        {
            if (hud?.UnscoredPractice == true) return "RALLY PRACTICE\nNo match score";
            var s = snapshot.Score; string a = hud?.TeamAName ?? "Team A", b = hud?.TeamBName ?? "Team B";
            string state = s.Tiebreak ? "TIE-BREAK" : s.PointsA == PointScore.Advantage ? "Advantage " + a :
                s.PointsB == PointScore.Advantage ? "Advantage " + b : s.PointsA == PointScore.Forty && s.PointsB == PointScore.Forty ? "Deuce" : "Points";
            return a + "   " + Points(s, Team.A) + " : " + Points(s, Team.B) + "   " + b + "\n" +
                "Sets " + s.SetsA + ":" + s.SetsB + "   Games " + s.GamesA + ":" + s.GamesB + "   " + state;
        }
        public static string Health(InputHealth health) => health == InputHealth.Ready ? "Ready" : health == InputHealth.TrackingLost ? "Tracking lost" :
            health == InputHealth.AwaitingReadiness ? "Awaiting readiness" : health == InputHealth.Unavailable ? "Readiness unavailable" : health.ToString();
        public static string Timing(TimingResult result) => result == TimingResult.GoodTiming ? "Good Timing" : result == TimingResult.TooEarly ? "Too Early" : "Too Late";
        public static string Measurement(float? value, string unit) => value.HasValue && !float.IsNaN(value.Value) && !float.IsInfinity(value.Value) && value.Value >= 0 ? value.Value.ToString("0.#") + unit : "Unavailable";
    }
}
