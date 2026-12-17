using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MotionTennis.Presentation
{
    // Internal read-only projection of motion.v03. These types are not a wire codec.
    public enum Team { A = 1, B = 2 }
    public enum PlayerSlot { A1 = 1, A2 = 2, B1 = 3, B2 = 4 }
    public enum MatchPhase { Ready = 1, Playing = 2, Paused = 3, Finished = 4 }
    public enum MovementMode { Holding = 1, Serving = 2, Receiving = 3, Covering = 4, Intercepting = 5 }
    public enum ServePhase { Ready = 1, Lift = 2, Toss = 3, Contact = 4, InFlight = 5, Rally = 6, Fault = 7, Let = 8, Interrupted = 9 }
    public enum ServiceSide { Deuce = 1, Ad = 2 }
    public enum PointScore { Love = 0, Fifteen = 1, Thirty = 2, Forty = 3, Advantage = 4 }
    public enum RuleEventKind
    {
        TossStarted = 1, TossCancelled = 2, ServeAttempt = 3, LegalContact = 4,
        BallBounce = 5, BallOut = 6, ServeFault = 7, ServeLet = 8, PointAwarded = 9,
        GameAwarded = 10, SetAwarded = 11, MatchAwarded = 12, EndsChanged = 13,
        TechnicalPause = 14, PlayResumed = 15
    }

    public readonly struct WorldVector
    {
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public WorldVector(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    internal static class ReadOnlyCopy
    {
        public static ReadOnlyCollection<T> Of<T>(IEnumerable<T> source) =>
            new List<T>(source ?? throw new ArgumentNullException(nameof(source))).AsReadOnly();
    }

    public sealed class PlayerBinding
    {
        public PlayerSlot Slot { get; }
        public Team Team => (int)Slot <= 2 ? Team.A : Team.B;
        public uint ControllerId { get; }
        public Guid ControllerSessionId { get; }
        public Guid TrackingSessionId { get; }
        public uint PersonId { get; }
        public uint AvatarId { get; }
        public uint AssociationVersion { get; }
        public uint CalibrationId { get; }
        public bool RightHand { get; }
        public uint PhysicalStationId { get; }
        public PlayerBinding(PlayerSlot slot, uint controllerId, Guid controllerSessionId,
            Guid trackingSessionId, uint personId, uint avatarId, uint associationVersion,
            uint calibrationId, bool rightHand, uint physicalStationId)
        {
            Slot = slot; ControllerId = controllerId; ControllerSessionId = controllerSessionId;
            TrackingSessionId = trackingSessionId; PersonId = personId; AvatarId = avatarId;
            AssociationVersion = associationVersion; CalibrationId = calibrationId;
            RightHand = rightHand; PhysicalStationId = physicalStationId;
        }
    }

    public sealed class MatchRules
    {
        public uint SetsToWin { get; }
        public uint GamesToWinSet { get; }
        public uint MinimumGameLead { get; }
        public uint TiebreakAtGames { get; }
        public uint TiebreakPointsToWin { get; }
        public uint TiebreakMinimumLead { get; }
        public bool FinalSetTiebreak { get; }
        public string TuningSha256 { get; }
        public MatchRules(uint setsToWin, uint gamesToWinSet, uint minimumGameLead,
            uint tiebreakAtGames, uint tiebreakPointsToWin, uint tiebreakMinimumLead,
            bool finalSetTiebreak, string tuningSha256)
        {
            SetsToWin = setsToWin; GamesToWinSet = gamesToWinSet; MinimumGameLead = minimumGameLead;
            TiebreakAtGames = tiebreakAtGames; TiebreakPointsToWin = tiebreakPointsToWin;
            TiebreakMinimumLead = tiebreakMinimumLead; FinalSetTiebreak = finalSetTiebreak;
            TuningSha256 = tuningSha256;
        }
    }

    public sealed class MatchConfiguration
    {
        public uint RosterRevision { get; }
        public uint RulesRevision { get; }
        public string ConfigurationSha256 { get; }
        public ReadOnlyCollection<PlayerBinding> Players { get; }
        public MatchRules Rules { get; }
        public MatchConfiguration(uint rosterRevision, uint rulesRevision, string configurationSha256,
            IEnumerable<PlayerBinding> players, MatchRules rules)
        {
            RosterRevision = rosterRevision; RulesRevision = rulesRevision;
            ConfigurationSha256 = configurationSha256; Players = ReadOnlyCopy.Of(players);
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }
    }

    public sealed class BallState
    {
        public WorldVector PositionM { get; }
        public WorldVector VelocityMps { get; }
        public float RadiusM { get; }
        public uint CalibrationId { get; }
        public BallState(WorldVector positionM, WorldVector velocityMps, float radiusM, uint calibrationId)
        { PositionM = positionM; VelocityMps = velocityMps; RadiusM = radiusM; CalibrationId = calibrationId; }
    }

    public sealed class AvatarState
    {
        public PlayerSlot Slot { get; }
        public WorldVector PositionM { get; }
        public WorldVector VelocityMps { get; }
        public float HeadingRad { get; }
        public WorldVector TargetM { get; }
        public MovementMode Movement { get; }
        public PlayerSlot CoverageOwnerSlot { get; }
        public AvatarState(PlayerSlot slot, WorldVector positionM, WorldVector velocityMps,
            float headingRad, WorldVector targetM, MovementMode movement, PlayerSlot coverageOwnerSlot)
        {
            Slot = slot; PositionM = positionM; VelocityMps = velocityMps; HeadingRad = headingRad;
            TargetM = targetM; Movement = movement; CoverageOwnerSlot = coverageOwnerSlot;
        }
    }

    public sealed class ServeState
    {
        public ServePhase Phase { get; }
        public PlayerSlot ServerSlot { get; }
        public PlayerSlot ReceiverSlot { get; }
        public ServiceSide Side { get; }
        public uint Attempt { get; }
        public bool StrokeAttempted { get; }
        public bool NetTouched { get; }
        public ulong TossId { get; }
        public ReadOnlyCollection<PlayerSlot> ServiceOrder { get; }
        public ReadOnlyCollection<PlayerSlot> ReceivingOrder { get; }
        public uint ServiceTurnIndex { get; }
        public PlayerSlot TiebreakFirstServerSlot { get; }
        public ServeState(ServePhase phase, PlayerSlot serverSlot, PlayerSlot receiverSlot,
            ServiceSide side, uint attempt, bool strokeAttempted, bool netTouched, ulong tossId,
            IEnumerable<PlayerSlot> serviceOrder, IEnumerable<PlayerSlot> receivingOrder,
            uint serviceTurnIndex, PlayerSlot tiebreakFirstServerSlot)
        {
            Phase = phase; ServerSlot = serverSlot; ReceiverSlot = receiverSlot; Side = side;
            Attempt = attempt; StrokeAttempted = strokeAttempted; NetTouched = netTouched; TossId = tossId;
            ServiceOrder = ReadOnlyCopy.Of(serviceOrder); ReceivingOrder = ReadOnlyCopy.Of(receivingOrder);
            ServiceTurnIndex = serviceTurnIndex; TiebreakFirstServerSlot = tiebreakFirstServerSlot;
        }
    }

    public sealed class RallyState
    {
        public ulong RallyId { get; }
        public PlayerSlot? LastHitterSlot { get; }
        public Team? LastBounceTeam { get; }
        public uint BounceCount { get; }
        public bool NetTouched { get; }
        public bool ServiceReturnPending { get; }
        public uint ContactSlotMask { get; }
        public ulong ContactId { get; }
        public ulong BounceId { get; }
        public Team? PointWinner { get; }
        public RallyState(ulong rallyId, PlayerSlot? lastHitterSlot, Team? lastBounceTeam,
            uint bounceCount, bool netTouched, bool serviceReturnPending, uint contactSlotMask,
            ulong contactId, ulong bounceId, Team? pointWinner)
        {
            RallyId = rallyId; LastHitterSlot = lastHitterSlot; LastBounceTeam = lastBounceTeam;
            BounceCount = bounceCount; NetTouched = netTouched; ServiceReturnPending = serviceReturnPending;
            ContactSlotMask = contactSlotMask; ContactId = contactId; BounceId = bounceId; PointWinner = pointWinner;
        }
    }

    public sealed class CompletedSet
    {
        public uint GamesA { get; }
        public uint GamesB { get; }
        public bool HadTiebreak { get; }
        public ulong TiebreakPointsA { get; }
        public ulong TiebreakPointsB { get; }
        public CompletedSet(uint gamesA, uint gamesB, bool hadTiebreak = false,
            ulong tiebreakPointsA = 0, ulong tiebreakPointsB = 0)
        { GamesA = gamesA; GamesB = gamesB; HadTiebreak = hadTiebreak; TiebreakPointsA = tiebreakPointsA; TiebreakPointsB = tiebreakPointsB; }
    }

    public sealed class ScoreState
    {
        public PointScore PointsA { get; }
        public PointScore PointsB { get; }
        public uint GamesA { get; }
        public uint GamesB { get; }
        public uint SetsA { get; }
        public uint SetsB { get; }
        public bool Tiebreak { get; }
        public ulong TiebreakPointsA { get; }
        public ulong TiebreakPointsB { get; }
        public ReadOnlyCollection<CompletedSet> CompletedSets { get; }
        public ScoreState(PointScore pointsA, PointScore pointsB, uint gamesA, uint gamesB,
            uint setsA, uint setsB, bool tiebreak, ulong tiebreakPointsA, ulong tiebreakPointsB,
            IEnumerable<CompletedSet> completedSets)
        {
            PointsA = pointsA; PointsB = pointsB; GamesA = gamesA; GamesB = gamesB;
            SetsA = setsA; SetsB = setsB; Tiebreak = tiebreak; TiebreakPointsA = tiebreakPointsA;
            TiebreakPointsB = tiebreakPointsB; CompletedSets = ReadOnlyCopy.Of(completedSets);
        }
    }

    public sealed class MatchSnapshot
    {
        public Guid GameSessionId { get; }
        public ulong StateVersion { get; }
        public ulong SimulationTick { get; }
        public uint TickDurationUs { get; }
        public MatchConfiguration Configuration { get; }
        public BallState Ball { get; }
        public ReadOnlyCollection<AvatarState> Avatars { get; }
        public ServeState Serve { get; }
        public RallyState Rally { get; }
        public ScoreState Score { get; }
        public bool TeamANearEnd { get; }
        public MatchPhase Phase { get; }
        public Team? Winner { get; }
        public ulong PointId { get; }
        public ulong StateTimePiUs { get; }
        public Guid PiReferenceSessionId { get; }
        public uint PiReferenceClockId { get; }
        public MatchSnapshot(Guid gameSessionId, ulong stateVersion, ulong simulationTick,
            uint tickDurationUs, MatchConfiguration configuration, BallState ball,
            IEnumerable<AvatarState> avatars, ServeState serve, RallyState rally, ScoreState score,
            bool teamANearEnd, MatchPhase phase, Team? winner, ulong pointId, ulong stateTimePiUs,
            Guid piReferenceSessionId, uint piReferenceClockId)
        {
            GameSessionId = gameSessionId; StateVersion = stateVersion; SimulationTick = simulationTick;
            TickDurationUs = tickDurationUs; Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            Ball = ball ?? throw new ArgumentNullException(nameof(ball)); Avatars = ReadOnlyCopy.Of(avatars);
            Serve = serve ?? throw new ArgumentNullException(nameof(serve)); Rally = rally ?? throw new ArgumentNullException(nameof(rally));
            Score = score ?? throw new ArgumentNullException(nameof(score)); TeamANearEnd = teamANearEnd; Phase = phase;
            Winner = winner; PointId = pointId; StateTimePiUs = stateTimePiUs;
            PiReferenceSessionId = piReferenceSessionId; PiReferenceClockId = piReferenceClockId;
        }
    }
}
