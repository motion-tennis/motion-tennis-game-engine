using System;
using System.Collections.Generic;

namespace MotionTennis.Presentation
{
    public enum ContactEffectKind { RacketContact, GroundBounce }
    public enum ContactEffectOrigin { AcceptedCommit, LocalPreview }
    // Optional read-only event projection. Position is the event position, not a future ball prediction.
    public sealed class ContactEffectEvent
    {
        public VisualEventKey Key { get; }
        public ContactEffectKind Kind { get; }
        public ContactEffectOrigin Origin { get; }
        public WorldVector PositionM { get; }
        public PlayerSlot? Slot { get; }
        public ContactEffectEvent(VisualEventKey key, ContactEffectKind kind, ContactEffectOrigin origin, WorldVector position, PlayerSlot? slot=null)
        {
            if (float.IsNaN(position.X) || float.IsNaN(position.Y) || float.IsNaN(position.Z) ||
                float.IsInfinity(position.X) || float.IsInfinity(position.Y) || float.IsInfinity(position.Z))
                throw new ArgumentOutOfRangeException(nameof(position));
            if(slot.HasValue&&!Enum.IsDefined(typeof(PlayerSlot),slot.Value))throw new ArgumentOutOfRangeException(nameof(slot));
            Key = key; Kind = kind; Origin = origin; PositionM = position; Slot=slot;
        }
    }
    public sealed class ContactEffectGate
    {
        // Retain every consumed identity for the active session; no replay after cache eviction.
        private readonly HashSet<VisualEventKey> consumed = new HashSet<VisualEventKey>();
        private Guid session;
        public int AcceptedCount { get; private set; }
        public void Reset() { consumed.Clear(); session = Guid.Empty; AcceptedCount = 0; }
        public bool TryAccept(PresentationFrame frame, ContactEffectEvent effect, SessionMode mode, bool hasRealProvider)
        {
            if (frame == null || effect == null || effect.Key.GameSessionId != frame.Snapshot.GameSessionId ||
                effect.Key.WriterEpoch != frame.WriterEpoch || effect.Key.BatchId != frame.BatchId) return false;
            if (effect.Kind != ContactEffectKind.RacketContact && effect.Kind != ContactEffectKind.GroundBounce) return false;
            bool trusted = mode == SessionMode.LocalPreview && effect.Origin == ContactEffectOrigin.LocalPreview && frame.Hud?.UnscoredPractice == true;
            if (mode == SessionMode.ConnectedSession && hasRealProvider && effect.Origin == ContactEffectOrigin.AcceptedCommit)
            {
                var required = effect.Kind == ContactEffectKind.RacketContact ? RuleEventKind.LegalContact : RuleEventKind.BallBounce;
                foreach (var item in frame.OrderedEvents)
                    if (item.Key.Equals(effect.Key) && item.Kind == required && (!effect.Slot.HasValue||item.Slot==effect.Slot)) { trusted = true; break; }
            }
            if (!trusted) return false;
            if (session != frame.Snapshot.GameSessionId) { Reset(); session = frame.Snapshot.GameSessionId; }
            if (!consumed.Add(effect.Key)) return false;
            AcceptedCount++; return true;
        }
    }
}
