using UnityEngine;

namespace MotionTennis.Presentation
{
    [CreateAssetMenu(menuName = "Motion Tennis/Player Motion Settings")]
    public sealed class PlayerMotionSettings : ScriptableObject
    {
        [Header("Presentation only: no root motion or hit authority")]
        [Min(.01f)] public float VelocityResponseSeconds = .12f;
        [Min(.01f)] public float PoseResponseSeconds = .075f;
        [Min(.01f)] public float StartStopSeconds = .15f;
        [Min(.01f)] public float IdleSpeedThreshold = .10f;
        [Min(.1f)] public float RunSpeedReference = 7;
        [Min(.1f)] public float BreathingPeriodSeconds = 4.2f;
        [Range(0,2)] public float BreathingDegrees = .65f;
        [Range(0,.02f)] public float WeightShiftM = .007f;
        [Range(0,5)] public float IdleHeadDegrees = 1.8f;
        [Range(0,35)] public float BallLookDegrees = 22;
        [Range(0,.15f)] public float ReadyHipDropM = .024f;
        [Range(0,.20f)] public float RunHipDropM = .11f;
        [Range(.5f,4)] public float WalkCyclesPerSecond = 1.25f;
        [Range(1,5)] public float RunCyclesPerSecond = 3;
        [Range(.4f,.8f)] public float WalkStanceFraction = .60f;
        [Range(.2f,.5f)] public float RunStanceFraction = .28f;
        [Range(.02f,.2f)] public float StepLiftM = .10f;
        [Range(.1f,.45f)] public float MaximumHalfStrideM = .34f;
        [Range(0,15)] public float ForwardLeanDegrees = 7;
        [Range(0,12)] public float SideLeanDegrees = 5;
        [Range(.2f,1)] public float SwingSeconds = .58f;
        [Range(0,35)] public float SwingTorsoDegrees = 21;
        [Range(0,1)] public float ReducedMotionIdleMultiplier = .25f;
        [Header("Accepted contact reaction / visual only")]
        public bool ContactReaction = true;
        [Range(.1f,.5f)] public float ContactReactionSeconds = .26f;
        [Range(0,12)] public float ContactTorsoDegrees = 7;
        [Range(0,6)] public float ContactLeanDegrees = 2.5f;
        [Range(0,8)] public float ContactShoulderDegrees = 4;
        [Header("External racket visuals only / never contact authority")]
        [Min(.01f)] public float RacketPoseResponseSeconds = .045f;
        [Range(.002f,.05f)] public float ArmReachMarginM = .012f;
        [Range(30,160)] public float MaximumTrackedWristDegrees = 110;
        public static PlayerMotionSettings Load() => Resources.Load<PlayerMotionSettings>("MotionTennis/Players/PlayerMotionSettings");
    }
    public enum PlayerMotionState { Idle, Starting, Moving, Stopping, Forehand, Backhand, Overhead, Toss, Paused, Review, Contact }
    public enum PlayerVisualStroke { Forehand, Backhand, Overhead, Toss }
    public enum PlayerMotionReviewPose { Automatic, Reference, Ready, Forehand, Backhand, OverheadLeft, OverheadRight }
}
