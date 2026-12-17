using System;
using MotionTennis.PhysicsUdp;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // Session-local visual references. Never changes the Pi's calibration_id or input eligibility.
    public sealed class PlayerPoseCalibration
    {
        public sealed class Reference
        {
            public readonly PhysicsIdentity Identity;
            public readonly bool RightHand,HasGripOrigin;
            public readonly Quaternion SensorAtRestRh;
            public readonly Vector3 GripAtRestUnity;
            public readonly int Samples;
            internal Reference(PhysicsIdentity identity,bool right,Quaternion sensor,Vector3 grip,bool hasGrip,int samples)
            { Identity=identity;RightHand=right;SensorAtRestRh=sensor;GripAtRestUnity=grip;HasGripOrigin=hasGrip;Samples=samples; }
        }
        private readonly Reference[] references=new Reference[4];
        private readonly string[] notices={"Not calibrated.","Not calibrated.","Not calibrated.","Not calibrated."};
        private int capturing=-1,samples,positionSamples;
        private bool rightHand;
        private PhysicsIdentity binding;
        private Quaternion first;
        private Vector4 sum;
        private Vector3 gripSum;
        private ulong began,stableAt,lastSample;
        private const ulong HoldUs=800000,MaximumCaptureUs=10000000,FreshUs=150000;
        public PlayerSlot? CapturingSlot => capturing<0?(PlayerSlot?)null:(PlayerSlot)(capturing+1);
        public bool IsCapturing => capturing>=0;
        public float Progress { get; private set; }
        public static Quaternion Sensor(PhysicsInput input) => new Quaternion(input.Orientation.X,input.Orientation.Y,input.Orientation.Z,input.Orientation.W).normalized;
        public static Vector3 Grip(PhysicsInput input) => new Vector3(input.Grip.X,input.Grip.Y,-input.Grip.Z);
        public bool Start(PlayerSlot slot,PhysicsSample sample,bool right,ulong now,out string reason)
        {
            int i=(int)slot-1;reason="";
            if(capturing>=0) { reason="Finish or cancel the current calibration first.";return false; }
            if(i<0||i>3||!Fresh(sample,now)||sample.Input.Identity.Slot!=(uint)slot)
            { reason="Wait for a fresh valid orientation for this Pi slot.";return false; }
            capturing=i;rightHand=right;binding=sample.Input.Identity;began=now;lastSample=0;
            ResetWindow();notices[i]="Hold arm down and keep the racket still for 0.8 s.";return true;
        }
        public void Update(PhysicsSample sample,bool right,ulong now)
        {
            if(capturing<0)return;
            if(now<began||now-began>MaximumCaptureUs) { Cancel("Calibration timed out. Hold still and retry.");return; }
            if(!Fresh(sample,now)) { notices[capturing]="Waiting for fresh input / keep arm down.";ResetWindow();return; }
            var input=sample.Input;
            if(!binding.SameBinding(input.Identity)||right!=rightHand)
            { Cancel("Source, binding, Pi calibration ID or playing hand changed. Retry.");return; }
            if(lastSample==input.Identity.Sample)return;
            lastSample=input.Identity.Sample;
            var q=Sensor(input);
            float angularRate=new Vector3(input.AngularVelocity.X,input.AngularVelocity.Y,input.AngularVelocity.Z).magnitude;
            if(angularRate>.45f||samples>0&&Quaternion.Angle(first,q)>5)
            { ResetWindow();notices[capturing]="Keep the physical racket still / stable window restarted.";return; }
            if(samples==0) { first=q;stableAt=sample.ReceivedUs; }
            if(Quaternion.Dot(first,q)<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
            sum+=new Vector4(q.x,q.y,q.z,q.w);samples++;
            if(input.PositionValid) { gripSum+=Grip(input);positionSamples++; }
            Progress=Mathf.Clamp01((sample.ReceivedUs-stableAt)/(float)HoldUs);
            notices[capturing]="Hold still / "+Mathf.RoundToInt(Progress*100)+"% / "+samples+" unique samples.";
            if(Progress<1||samples<12)return;
            Quaternion mean=new Quaternion(sum.x,sum.y,sum.z,sum.w).normalized;
            bool position=positionSamples>=12&&positionSamples>=samples*.8f;
            references[capturing]=new Reference(binding,rightHand,mean,position?gripSum/positionSamples:Vector3.zero,position,samples);
            notices[capturing]=position?"Arm-down reference saved locally / rotation + grip baseline.":
                "Arm-down rotation saved locally / no reliable camera grip baseline; IMU-only arm is a visual estimate.";
            capturing=-1;Progress=1;
        }
        public bool TryGet(PlayerSlot slot,PhysicsIdentity current,bool right,out Reference reference)
        {
            reference=references[(int)slot-1];
            return reference!=null&&reference.RightHand==right&&reference.Identity.SameBinding(current);
        }
        public string Status(PlayerSlot slot,PhysicsInput current,bool right)
        {
            int i=(int)slot-1;var reference=references[i];
            if(capturing==i)return notices[i];
            if(reference!=null&&(current==null||reference.RightHand!=right||!reference.Identity.SameBinding(current.Identity)))
                return "Reference belongs to another source/hand/configuration. Calibrate again.";
            return notices[i];
        }
        public void Reset(PlayerSlot slot)
        { int i=(int)slot-1;if(capturing==i)Cancel("Calibration cancelled.");references[i]=null;notices[i]="Not calibrated."; }
        public void Cancel(string reason="Calibration cancelled.")
        { if(capturing>=0)notices[capturing]=reason;capturing=-1;Progress=0; }
        private void ResetWindow() { samples=positionSamples=0;sum=Vector4.zero;gripSum=Vector3.zero;stableAt=0;Progress=0; }
        private static bool Fresh(PhysicsSample sample,ulong now) => sample.Input!=null&&sample.Input.Valid&&sample.Input.OrientationValid&&
            sample.Input.Quality!=3&&now>=sample.ReceivedUs&&now-sample.ReceivedUs<=FreshUs;
    }
    public static class CalibratedPoseMath
    {
        // Fixed sensor/racket mounting correction. Preserve current rotations in body axes.
        public static Quaternion Rotation(Quaternion currentPose,Quaternion capturedPose,Quaternion armDownPose) =>
            (currentPose*Quaternion.Inverse(capturedPose)*armDownPose).normalized;
        public static Vector3 Position(Vector3 currentGrip,Vector3 capturedGrip,Vector3 modelArmDownGrip) =>
            modelArmDownGrip+currentGrip-capturedGrip;
        // Cosmetic estimate only: IMU orientation cannot observe shoulder/elbow/hand translation.
        public static Vector3 AssistedGrip(Quaternion current,Pose down,Vector3 shoulder,float weight) =>
            shoulder+Quaternion.Slerp(Quaternion.identity,current*Quaternion.Inverse(down.rotation),Mathf.Clamp01(weight))*(down.position-shoulder);
    }
}
