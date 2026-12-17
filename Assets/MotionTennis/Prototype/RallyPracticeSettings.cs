using System;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [CreateAssetMenu(menuName = "Motion Tennis/Prototype/Rally Practice Settings")]
    public sealed class RallyPracticeSettings : ScriptableObject
    {
        [Header("Preview only: metres, seconds, canonical RH world")]
        [Range(1000, 20000)] public int TickDurationUs = 8333;
        [Min(.01f)] public float RunSpeed = 7;
        [Min(.01f)] public float Acceleration = 22;
        [Min(.01f)] public float Reach = 1.9f;
        [Min(.01f)] public float EarlyWindow = .18f;
        [Min(.01f)] public float LateWindow = .18f;
        [Min(.01f)] public float Cooldown = .45f;
        [Min(0)] public float ReleaseRearmDelay = .06f;
        [Header("Simplified preview physics")]
        [Min(.1f)] public float Gravity = 9.81f;
        [Range(.1f, 1)] public float BounceRestitution = .72f;
        [Min(.01f)] public float BallRadius = .08f;
        [Min(.1f)] public float ContactHeight = 1.1f;
        [Min(0)] public float MinimumReachHeight = .3f;
        [Min(.1f)] public float MaximumReachHeight = 2.8f;
        [Min(.1f)] public float TossSpeed = 5.8f;
        [Min(.1f)] public float OverheadContactHeight = 2.1f;
        [Min(.1f)] public float ReturnSpeed = 14;
        [Min(.1f)] public float MinimumFlightSeconds = .9f;
        [Min(.1f)] public float MinimumArcRise = 2.4f;
        [Range(0, 1)] public float ReturnAssistance = .9f;
        [Min(.1f)] public float AimDepth = 8.8f;
        [Min(.1f)] public float CoverDepth = 5.2f;
        [Min(.1f)] public float CoverSpread = 2.8f;
        [Min(.1f)] public float ResetDelay = 1.4f;
        public PlayerSlot Server = PlayerSlot.A1;
        public PlayerSlot FirstReceiver = PlayerSlot.B1;
        [Header("Read from the existing court art, never production collision")]
        public CourtArtSettings CourtArt;
        [Min(.1f)] public float MovementMargin = .4f;
        [Min(.1f)] public float MinimumNetDistance = .9f;
        [Min(1)] public int MaximumStepsPerFrame = 1024;

        public void ValidateSettings()
        {
            if (CourtArt == null) throw new InvalidOperationException("Rally Practice requires the existing court art settings.");
            CourtArt.ValidateDimensions();
            if (TickDurationUs < 1000 || TickDurationUs > 20000 || !(RunSpeed > 0 && Acceleration > 0 && Reach > 0 &&
                EarlyWindow > 0 && LateWindow > 0 && Cooldown > 0 && ReleaseRearmDelay >= 0 && Gravity > 0 &&
                BounceRestitution > 0 && BounceRestitution <= 1 && BallRadius > 0 && ContactHeight > BallRadius &&
                MinimumReachHeight >= 0 && MaximumReachHeight > OverheadContactHeight && OverheadContactHeight > ContactHeight &&
                TossSpeed * TossSpeed > 2 * Gravity * (OverheadContactHeight - ContactHeight) && ReturnSpeed > 0 &&
                MinimumFlightSeconds > 0 && MinimumArcRise > 0 && ReturnAssistance >= 0 && ReturnAssistance <= 1 &&
                AimDepth > MinimumNetDistance && AimDepth < CourtArt.CourtLength / 2 - MovementMargin &&
                CoverDepth >= MinimumNetDistance && CoverDepth < CourtArt.CourtLength / 2 - MovementMargin &&
                CoverSpread > 0 && CoverSpread < CourtArt.DoublesWidth / 2 - MovementMargin &&
                MovementMargin > 0 && MinimumNetDistance > 0 && ResetDelay > 0 && MaximumStepsPerFrame > 0) ||
                !Enum.IsDefined(typeof(PlayerSlot), Server) || !Enum.IsDefined(typeof(PlayerSlot), FirstReceiver) ||
                ((int)Server <= 2) == ((int)FirstReceiver <= 2))
                throw new InvalidOperationException("Invalid Rally Practice tuning or server/first receiver roles.");
        }
    }
}
