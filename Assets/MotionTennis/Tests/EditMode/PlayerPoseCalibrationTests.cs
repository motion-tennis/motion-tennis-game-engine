using System;
using MotionTennis.PhysicsUdp;
using NUnit.Framework;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    // User-run math/state checks. No sockets, runtime scene or hardware calibration.
    public sealed class PlayerPoseCalibrationTests
    {
        private const string InputHex="10041801200152230a12080110011801200128013001380140014801180120015205250000803f58017802";
        private static PhysicsInput Input(ulong sample,Quaternion q,bool position=false)
        {
            var bytes=new byte[InputHex.Length/2];for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(InputHex.Substring(i*2,2),16);
            var input=PhysicsCodec.Decode(bytes).Input;
            // Fixture construction only; production consumers receive read-only physics messages.
            Set(input,"Identity",new PhysicsIdentity(1,1,1,1,sample,sample,1,1,1));
            Set(input,"Orientation",new Float4(q.x,q.y,q.z,q.w));
            Set(input,"PositionValid",position);Set(input,"Quality",position?1u:2u);
            if(position) { Set(input,"Grip",new Float3(.1f,-.5f,-.35f));Set(input,"CameraFrame",1UL);Set(input,"Person",1u); }
            return input;
        }
        private static void Set(PhysicsInput input,string name,object value) => typeof(PhysicsInput).GetProperty(name).SetValue(input,value);
        private static PlayerPoseCalibration Calibrate(bool position=false)
        {
            var bank=new PlayerPoseCalibration();var rest=Quaternion.Euler(23,47,-61);
            var initial=new PhysicsSample(Input(1,rest,position),1000000);
            Assert.That(bank.Start(PlayerSlot.A1,initial,true,1000000,out var reason),Is.True,reason);
            for(ulong i=1;i<=18;i++)
            {
                var q=i%2==0?rest:new Quaternion(-rest.x,-rest.y,-rest.z,-rest.w);
                bank.Update(new PhysicsSample(Input(i,q,position),1000000+i*50000),true,1000000+i*50000);
            }
            return bank;
        }
        [Test] public void NeutralCorrectionPreservesBodyAxisSwingInsteadOfRotatingCameraOrWorld()
        {
            var rest=Quaternion.Euler(23,47,-61);var down=Quaternion.Euler(0,0,180);var swing=Quaternion.Euler(40,15,0);
            Assert.That(Quaternion.Angle(CalibratedPoseMath.Rotation(rest,rest,down),down),Is.LessThan(.1f));
            var actual=CalibratedPoseMath.Rotation(swing*rest,rest,down);
            Assert.That(Quaternion.Angle(actual,swing*down),Is.LessThan(.1f));
            foreach(float yaw in new[]{0f,180f})
            {
                var body=Quaternion.Euler(0,yaw,0);
                Assert.That(Quaternion.Angle(body*actual,body*swing*down),Is.LessThan(.1f));
            }
        }
        [Test] public void CalibrationHandlesQuaternionSignAndKeepsPositionValiditySeparate()
        {
            foreach(bool position in new[]{false,true})
            {
                var bank=Calibrate(position);
                Assert.That(bank.TryGet(PlayerSlot.A1,new PhysicsIdentity(1,1,1,1,99,99,1,1,1),true,out var reference),Is.True);
                Assert.That(reference.HasGripOrigin,Is.EqualTo(position));Assert.That(reference.Samples,Is.GreaterThanOrEqualTo(12));
                Assert.That(Quaternion.Angle(reference.SensorAtRestRh,Quaternion.Euler(23,47,-61)),Is.LessThan(.1f));
                if(position)Assert.That(Vector3.Distance(reference.GripAtRestUnity,new Vector3(.1f,-.5f,.35f)),Is.LessThan(.0001f));
                Assert.That(reference.Identity.Calibration,Is.EqualTo(1),"Local visual calibration must not rewrite the Pi's ID.");
            }
        }
        [Test] public void RepeatedSnapshotsCannotCompleteCalibrationAndChangedBindingsCannotReuseIt()
        {
            var bank=new PlayerPoseCalibration();
            Assert.That(bank.Start(PlayerSlot.A1,new PhysicsSample(Input(1,Quaternion.identity),1000000),true,1000000,out _),Is.True);
            for(ulong i=0;i<30;i++)bank.Update(new PhysicsSample(Input(1,Quaternion.identity),1000000+i*50000),true,1000000+i*50000);
            Assert.That(bank.TryGet(PlayerSlot.A1,new PhysicsIdentity(1,1,1,1,1,1,1,1,1),true,out _),Is.False);
            bank=Calibrate();
            Assert.That(bank.TryGet(PlayerSlot.A1,new PhysicsIdentity(1,1,1,2,99,99,1,1,1),true,out _),Is.False);
            Assert.That(bank.TryGet(PlayerSlot.A1,new PhysicsIdentity(1,2,1,1,99,99,1,1,1),true,out _),Is.False);
            Assert.That(bank.TryGet(PlayerSlot.A1,new PhysicsIdentity(1,1,1,1,99,99,1,1,2),true,out _),Is.False);
            Assert.That(bank.TryGet(PlayerSlot.A1,new PhysicsIdentity(1,1,1,1,99,99,1,1,1),false,out _),Is.False);
        }
        [Test] public void CameraPositionKeepsMeasuredDeltaAndImuAssistKeepsItsVisualArmLength()
        {
            var captured=new Vector3(.1f,-.5f,.35f);var model=new Vector3(.25f,-.6f,.03f);var delta=new Vector3(-.2f,.4f,.1f);
            Assert.That(Vector3.Distance(CalibratedPoseMath.Position(captured+delta,captured,model),model+delta),Is.LessThan(.0001f));
            var down=new Pose(model,Quaternion.Euler(0,0,180));var shoulder=new Vector3(.25f,0,0);
            Assert.That(Vector3.Distance(CalibratedPoseMath.AssistedGrip(down.rotation,down,shoulder,.65f),model),Is.LessThan(.0001f));
            var assisted=CalibratedPoseMath.AssistedGrip(Quaternion.Euler(60,0,90)*down.rotation,down,shoulder,.65f);
            Assert.That(Vector3.Distance(assisted,shoulder),Is.EqualTo(Vector3.Distance(model,shoulder)).Within(.0001f));
        }
    }
}
