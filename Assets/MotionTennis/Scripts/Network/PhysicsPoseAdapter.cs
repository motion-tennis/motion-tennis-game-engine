using UnityEngine;

namespace MotionTennis.Presentation
{
    public static class PhysicsPoseAdapter
    {
        // The Pi integration-test fusion treats sensor axes as racket axes; its shaft is +X.
        // Face normal is not specified by the wire contract, so expose the mounting basis.
        // This preview default (+X shaft/+Z face) must be calibrated for the physical IMU.
        public static Quaternion SensorToPose(Quaternion sensorToBodyRh,Vector3 shaftInSensorRh,Vector3 normalInSensorRh)
        {
            if(!Finite(shaftInSensorRh)||!Finite(normalInSensorRh))throw new System.ArgumentException("Sensor axes must be finite.");
            Vector3 shaft=shaftInSensorRh.normalized;
            Vector3 normal=Vector3.ProjectOnPlane(normalInSensorRh,shaft).normalized;
            if(shaft.sqrMagnitude<.99f||normal.sqrMagnitude<.99f)
                throw new System.ArgumentException("Sensor shaft/face axes must be finite, nonzero and nonparallel.");
            // Pose-local +Y shaft, +Z face -> configured sensor basis, then RH -> Unity reflection.
            Quaternion poseToSensorRh=Quaternion.LookRotation(normal,shaft);
            Quaternion rh=sensorToBodyRh*poseToSensorRh;
            return CourtSpace.ToUnityRotation(rh.x,rh.y,rh.z,rh.w);
        }
        private static bool Finite(Vector3 v) => !float.IsNaN(v.x)&&!float.IsNaN(v.y)&&!float.IsNaN(v.z)&&
            !float.IsInfinity(v.x)&&!float.IsInfinity(v.y)&&!float.IsInfinity(v.z);
    }
}
