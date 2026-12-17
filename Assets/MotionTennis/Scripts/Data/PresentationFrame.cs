using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MotionTennis.Presentation
{
    public readonly struct VisualEventKey : IEquatable<VisualEventKey>
    {
        public Guid GameSessionId { get; }
        public ulong WriterEpoch { get; }
        public ulong BatchId { get; }
        public uint EventIndex { get; }
        public VisualEventKey(Guid gameSessionId, ulong writerEpoch, ulong batchId, uint eventIndex)
        { GameSessionId = gameSessionId; WriterEpoch = writerEpoch; BatchId = batchId; EventIndex = eventIndex; }
        public bool Equals(VisualEventKey other) => GameSessionId == other.GameSessionId &&
            WriterEpoch == other.WriterEpoch && BatchId == other.BatchId && EventIndex == other.EventIndex;
        public override bool Equals(object obj) => obj is VisualEventKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(GameSessionId, WriterEpoch, BatchId, EventIndex);
    }

    public sealed class VisualEvent
    {
        public VisualEventKey Key { get; }
        public RuleEventKind Kind { get; }
        public ulong PointId { get; }
        public PlayerSlot? Slot { get; }
        public Team? Team { get; }
        public bool HasCause { get; }
        public uint CauseDecisionIndex { get; }
        public ulong SimulationTick { get; }
        public uint ServeAttempt { get; }
        public VisualEvent(VisualEventKey key, RuleEventKind kind, ulong pointId, PlayerSlot? slot,
            Team? team, bool hasCause, uint causeDecisionIndex, ulong simulationTick, uint serveAttempt)
        {
            Key = key; Kind = kind; PointId = pointId; Slot = slot; Team = team;
            HasCause = hasCause; CauseDecisionIndex = causeDecisionIndex;
            SimulationTick = simulationTick; ServeAttempt = serveAttempt;
        }
    }

    public sealed class PresentationFrame
    {
        public MatchSnapshot Snapshot { get; }
        public ulong WriterEpoch { get; }
        public ulong BatchId { get; }
        public ReadOnlyCollection<VisualEvent> OrderedEvents { get; }
        public HudProjection Hud { get; }
        public ReadOnlyCollection<ContactEffectEvent> ContactEffects { get; }
        public PresentationFrame(MatchSnapshot snapshot, ulong writerEpoch, ulong batchId, IEnumerable<VisualEvent> events, HudProjection hud = null,
            IEnumerable<ContactEffectEvent> contactEffects = null)
        {
            Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            WriterEpoch = writerEpoch; BatchId = batchId; OrderedEvents = ReadOnlyCopy.Of(events);
            Hud = hud;
            ContactEffects = ReadOnlyCopy.Of(contactEffects ?? Array.Empty<ContactEffectEvent>());
            var contactKeys = new HashSet<VisualEventKey>();
            foreach (var effect in ContactEffects)
                if (effect == null || effect.Key.GameSessionId != snapshot.GameSessionId || effect.Key.WriterEpoch != writerEpoch ||
                    effect.Key.BatchId != batchId || !contactKeys.Add(effect.Key))
                    throw new ArgumentException("Contact effects must retain a unique identity in their publication.", nameof(contactEffects));
            uint previous = 0;
            for (int i = 0; i < OrderedEvents.Count; i++)
            {
                var item = OrderedEvents[i];
                if (item == null || item.Key.GameSessionId != snapshot.GameSessionId ||
                    item.Key.WriterEpoch != writerEpoch || item.Key.BatchId != batchId ||
                    (i > 0 && item.Key.EventIndex <= previous))
                    throw new ArgumentException("Visual events must retain their publication identity and strict order.", nameof(events));
                previous = item.Key.EventIndex;
            }
        }
    }

    // Providers publish immutable frames atomically on the Unity main thread.
    public interface IMatchPresentationProvider
    {
        string DisplayName { get; }
        bool IsMock { get; }
        string UnavailableReason { get; }
        bool TryGetFrame(out PresentationFrame frame);
    }

    public sealed class VisualEventHistory
    {
        private readonly int capacity;
        private readonly Queue<VisualEventKey> order = new Queue<VisualEventKey>();
        private readonly HashSet<VisualEventKey> seen = new HashSet<VisualEventKey>();
        public VisualEventHistory(int capacity = 256)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.capacity = capacity;
        }
        public bool TryRemember(VisualEventKey key)
        {
            if (!seen.Add(key)) return false;
            order.Enqueue(key);
            if (order.Count > capacity) seen.Remove(order.Dequeue());
            return true;
        }
        public void Clear() { seen.Clear(); order.Clear(); }
    }
}
