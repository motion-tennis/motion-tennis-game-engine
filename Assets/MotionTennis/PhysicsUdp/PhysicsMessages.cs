using System;
using System.Diagnostics;

namespace MotionTennis.PhysicsUdp
{
    // motion-tennis-physics-engine/proto/motion_v04.proto, NOT motion.unity.v04.
    public enum PhysicsDisposition : uint { Unspecified, AppliedNoContact, Hit, CompletedMiss, InvalidInput, TechnicalFailure }
    public enum PhysicsServeDisposition : uint { NotSupplied, Used, IrrelevantPhase, WrongServer, Stale, Duplicate }
    public readonly struct Float3
    {
        public readonly float X,Y,Z;
        public Float3(float x,float y,float z) { X=x;Y=y;Z=z; }
        public bool Finite => IsFinite(X)&&IsFinite(Y)&&IsFinite(Z);
        internal static bool IsFinite(float v) => !float.IsNaN(v)&&!float.IsInfinity(v);
    }
    public readonly struct Float4
    {
        public readonly float X,Y,Z,W;
        public Float4(float x,float y,float z,float w) { X=x;Y=y;Z=z;W=w; }
        public bool IsUnit => Float3.IsFinite(X)&&Float3.IsFinite(Y)&&Float3.IsFinite(Z)&&Float3.IsFinite(W)&&
            Math.Abs((double)X*X+(double)Y*Y+(double)Z*Z+(double)W*W-1)<.01;
    }
    public readonly struct PhysicsIdentity : IEquatable<PhysicsIdentity>
    {
        public readonly ulong Run,PiSession,Boot,Request,Sample;
        public readonly uint Controller,Slot,Association,Calibration;
        public PhysicsIdentity(ulong run,ulong pi,uint controller,ulong boot,ulong request,ulong sample,uint slot,uint association,uint calibration)
        { Run=run;PiSession=pi;Controller=controller;Boot=boot;Request=request;Sample=sample;Slot=slot;Association=association;Calibration=calibration; }
        public bool Valid => Run>0&&PiSession>0&&Controller>0&&Boot>0&&Request>0&&Sample>0&&Slot>=1&&Slot<=4&&Association>0&&Calibration>0;
        public bool Equals(PhysicsIdentity b) => Run==b.Run&&PiSession==b.PiSession&&Controller==b.Controller&&Boot==b.Boot&&
            Request==b.Request&&Sample==b.Sample&&Slot==b.Slot&&Association==b.Association&&Calibration==b.Calibration;
        public override bool Equals(object obj) => obj is PhysicsIdentity id&&Equals(id);
        public override int GetHashCode() => unchecked((int)(PiSession^Boot^Request^Sample)^((int)Controller*397));
        public bool SameBinding(PhysicsIdentity b) => Run==b.Run&&PiSession==b.PiSession&&Controller==b.Controller&&Boot==b.Boot&&
            Slot==b.Slot&&Association==b.Association&&Calibration==b.Calibration;
    }
    public sealed class PhysicsInput
    {
        public PhysicsIdentity Identity { get; internal set; }
        public ulong ImuSourceUs { get; internal set; }
        public ulong CapturePiUs { get; internal set; }
        public ulong FusionPiUs { get; internal set; }
        public ulong CameraFrame { get; internal set; }
        public uint Person { get; internal set; }
        public Float3 Grip { get; internal set; }
        public bool PositionValid { get; internal set; }
        public bool DepthMeasured { get; internal set; }
        public Float4 Orientation { get; internal set; }
        public bool OrientationValid { get; internal set; }
        public Float3 AngularVelocity { get; internal set; }
        public Float3 LinearVelocity { get; internal set; }
        public bool LinearVelocityValid { get; internal set; }
        public uint Quality { get; internal set; }
        public bool ServeCandidate { get; internal set; }
        public uint Gesture { get; internal set; }
        public ulong ServeOnsetPiUs { get; internal set; }
        public bool Valid => Identity.Valid&&Grip.Finite&&Orientation.IsUnit&&AngularVelocity.Finite&&
            (!LinearVelocityValid||LinearVelocity.Finite)&&Quality>=1&&Quality<=3&&CapturePiUs>0&&FusionPiUs>=CapturePiUs&&
            (ServeCandidate?Gesture>0&&ServeOnsetPiUs>0&&ServeOnsetPiUs<=FusionPiUs:Gesture==0);
    }
    public sealed class PhysicsControllerStatus
    {
        public uint Controller { get; internal set; }
        public uint Slot { get; internal set; }
        public bool Connected { get; internal set; }
        public uint SampleAgeMs { get; internal set; }
        public float SamplesPerSecond { get; internal set; }
    }
    public sealed class PhysicsStatus
    {
        public ulong PiSession { get; internal set; }
        public ulong PiTimeUs { get; internal set; }
        public bool CameraConnected { get; internal set; }
        public uint CameraAgeMs { get; internal set; }
        public PhysicsControllerStatus[] Controllers { get; internal set; }=Array.Empty<PhysicsControllerStatus>();
        public ulong InputsSent { get; internal set; }
        public ulong ResultsAccepted { get; internal set; }
        public ulong Timeouts { get; internal set; }
        public ulong FeedbackRouted { get; internal set; }
        public ulong InputsRejected { get; internal set; }
        public ulong ResultsRejected { get; internal set; }
        public ulong RepliesSent { get; internal set; }
    }
    public sealed class PhysicsEnvelope
    {
        public ulong Session { get; internal set; }
        public ulong Sequence { get; internal set; }
        public PhysicsInput Input { get; internal set; }
        public PhysicsStatus Status { get; internal set; }
    }
    public readonly struct PhysicsSample
    {
        public readonly PhysicsInput Input;
        public readonly ulong ReceivedUs;
        public PhysicsSample(PhysicsInput input,ulong received) { Input=input;ReceivedUs=received; }
    }
    public static class PhysicsClock
    {
        public static ulong NowUs => (ulong)(Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency*1000000.0);
    }
}
