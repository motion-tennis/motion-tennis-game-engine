using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MotionTennis.Presentation
{
    public enum MockFixture { Ready, Rally, Paused, EndChange, Finished, HighBall }

    [DisallowMultipleComponent]
    public sealed class MockMatchProvider : MonoBehaviour, IMatchPresentationProvider
    {
        private readonly Dictionary<MockFixture, PresentationFrame> fixtures = new Dictionary<MockFixture, PresentationFrame>();
        private PlayerBinding[] previewRoster;
        [SerializeField] private bool hudPreviewEnabled;
        private PreviewHudSimulation hudSimulation;
        public bool HudPreviewEnabled => hudPreviewEnabled;
        public bool PreviewPlaybackActive { get; set; }
        public bool ManualPreviewClock { get; set; }
        public PreviewHudSimulation HudSimulation => hudSimulation ?? (hudSimulation = new PreviewHudSimulation());
        public void ConfigureHudPreview(bool enabled) { hudPreviewEnabled = enabled; if (enabled) HudSimulation.Select(HudFixture.Ready); }
        public void SelectHudFixture(HudFixture fixture) { if (hudPreviewEnabled) HudSimulation.Select(fixture); }
        public bool HandlePreviewInput(PlayerSlot slot) => hudPreviewEnabled && HudSimulation.HandleInput(slot,
            HudSimulation.GetFrame(previewRoster, PreviewRosterRevision).Snapshot.GameSessionId);
        private void Update() { if (hudPreviewEnabled && PreviewPlaybackActive && !ManualPreviewClock) HudSimulation.Advance(Time.deltaTime); }
        public uint PreviewRosterRevision { get; private set; } = 1;
        public string DisplayName => "Local Preview / MockMatchProvider";
        public bool IsMock => true;
        public string UnavailableReason => string.Empty;
        public MockFixture CurrentFixture { get; private set; }

        public void SelectFixture(MockFixture fixture)
        {
            if (!Enum.IsDefined(typeof(MockFixture), fixture)) throw new ArgumentOutOfRangeException(nameof(fixture));
            CurrentFixture = fixture;
            if (hudPreviewEnabled) HudSimulation.Select(fixture == MockFixture.Paused ? HudFixture.TechnicalPause : fixture == MockFixture.Ready ? HudFixture.Ready : HudFixture.Rally);
        }

        public bool TryGetFrame(out PresentationFrame frame)
        {
            if (hudPreviewEnabled) { frame = HudSimulation.GetFrame(previewRoster, PreviewRosterRevision); return true; }
            if (!fixtures.TryGetValue(CurrentFixture, out frame))
            {
                frame = CreateFixture(CurrentFixture, previewRoster, PreviewRosterRevision);
                fixtures.Add(CurrentFixture, frame);
            }
            return true;
        }

        public void SetPreviewRoster(IEnumerable<PlayerBinding> players)
        {
            var copy = players.OrderBy(p => p.Slot).ToArray();
            if (copy.Length != 4 || copy.Select(p => p.Slot).Distinct().Count() != 4)
                throw new ArgumentException("A preview roster requires four unique slots.", nameof(players));
            previewRoster = copy; PreviewRosterRevision++; fixtures.Clear(); CurrentFixture = MockFixture.Ready;
            if (hudPreviewEnabled) HudSimulation.Select(HudFixture.Ready);
        }

        public static PresentationFrame CreateFixture(MockFixture fixture, IReadOnlyList<PlayerBinding> roster = null, uint rosterRevision = 1)
        {
            var session = Guid.Parse("4bd29140-cdd7-4c0a-a539-" + rosterRevision.ToString("000000000000"));
            var tracking = Guid.Parse("4bd29140-cdd7-4c0a-a539-000000000002");
            var piSession = Guid.Parse("4bd29140-cdd7-4c0a-a539-000000000003");
            var players = new List<PlayerBinding>();
            var avatars = new List<AvatarState>();
            bool changed = fixture == MockFixture.EndChange;
            bool finished = fixture == MockFixture.Finished;
            bool ready = fixture == MockFixture.Ready;
            for (int i = 1; i <= 4; i++)
            {
                var slot = (PlayerSlot)i;
                players.Add(new PlayerBinding(slot, (uint)(100 + i),
                    Guid.Parse($"4bd29140-cdd7-4c0a-a539-{i + 10:000000000000}"),
                    tracking, (uint)i, (uint)i, 1, 1, i != 2, (uint)i));
                float x = i % 2 == 1 ? -2.5f : 2.5f;
                float z = i <= 2 ? (i == 1 ? 10 : 5) : (i == 3 ? -10 : -5);
                if (changed) z = -z;
                avatars.Add(new AvatarState(slot, new WorldVector(x, 0, z), new WorldVector(0, 0, 0),
                    z > 0 ? Mathf.PI : 0, new WorldVector(x, 0, z),
                    ready ? MovementMode.Holding : MovementMode.Covering, slot));
            }
            // Fixed fixture metadata; these hashes do not claim canonical encoded setup bytes.
            var config = new MatchConfiguration(rosterRevision, 1, new string('0', 64), roster ?? players,
                new MatchRules(2, 6, 2, 6, 7, 2, true, new string('0', 64)));
            var score = finished
                ? new ScoreState(PointScore.Love, PointScore.Love, 6, 3, 2, 1, false, 0, 0,
                    new[] { new CompletedSet(6, 4), new CompletedSet(4, 6), new CompletedSet(6, 3) })
                : new ScoreState(ready ? PointScore.Love : PointScore.Forty,
                    ready ? PointScore.Love : PointScore.Thirty, ready ? 0u : 2u,
                    ready ? 0u : 1u, 0, 0, false, 0, 0, Array.Empty<CompletedSet>());
            var phase = ready ? MatchPhase.Ready : fixture == MockFixture.Paused ? MatchPhase.Paused :
                finished ? MatchPhase.Finished : MatchPhase.Playing;
            ulong version = (ulong)fixture + 1;
            ulong tick = (version - 1) * 240;
            var serve = new ServeState(ready ? ServePhase.Ready : ServePhase.Rally,
                PlayerSlot.A1, PlayerSlot.B1, ServiceSide.Deuce, 1, !ready, false, ready ? 0ul : 1ul,
                new[] { PlayerSlot.A1, PlayerSlot.B1, PlayerSlot.A2, PlayerSlot.B2 },
                new[] { PlayerSlot.A1, PlayerSlot.A2, PlayerSlot.B1, PlayerSlot.B2 }, 0, PlayerSlot.A1);
            var snapshot = new MatchSnapshot(session, version, tick, 5000, config,
                new BallState(new WorldVector(ready ? -2.5f : .6f, ready ? 1.1f : fixture == MockFixture.HighBall ? 6 : 2.3f,
                    ready ? 10 : fixture == MockFixture.HighBall ? -8 : changed ? -1.5f : 1.5f), new WorldVector(0, 0, 0), .0335f, 1),
                avatars, serve, new RallyState(1, ready ? (PlayerSlot?)null : PlayerSlot.A1,
                    null, 0, false, false, ready ? 0u : 1u, ready ? 0ul : 1ul, 0,
                    finished ? Team.A : (Team?)null), score, !changed, phase,
                finished ? Team.A : (Team?)null, 1, tick * 5000, piSession, 1);
            var events = new List<VisualEvent>();
            Action<RuleEventKind> add = kind => events.Add(new VisualEvent(
                new VisualEventKey(session, 1, version, (uint)(8 + events.Count)), kind, 1,
                kind == RuleEventKind.LegalContact ? PlayerSlot.A1 : (PlayerSlot?)null,
                finished ? Team.A : (Team?)null, false, 0, tick, 1));
            if (fixture == MockFixture.Rally) add(RuleEventKind.LegalContact);
            if (fixture == MockFixture.Paused) add(RuleEventKind.TechnicalPause);
            if (changed) add(RuleEventKind.EndsChanged);
            if (finished)
            {
                add(RuleEventKind.PointAwarded); add(RuleEventKind.GameAwarded);
                add(RuleEventKind.SetAwarded); add(RuleEventKind.MatchAwarded);
            }
            return new PresentationFrame(snapshot, 1, version, events);
        }
    }
}
