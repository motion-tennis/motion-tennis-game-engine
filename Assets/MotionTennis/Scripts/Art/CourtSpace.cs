using System;
using UnityEngine;

namespace MotionTennis.Presentation
{
    public static class CourtSpace
    {
        // Canonical RH metres -> Unity LH metres. Geometry is authored in Unity space.
        public static Vector3 ToUnity(WorldVector world) => new Vector3(world.X, world.Y, -world.Z);
        public static WorldVector ToWorld(Vector3 unity) => new WorldVector(unity.x, unity.y, -unity.z);

        public static Quaternion ToUnityRotation(float x, float y, float z, float w)
        {
            if (x * x + y * y + z * z + w * w < 1e-12f)
                throw new ArgumentException("A rotation quaternion must have nonzero length.");
            // For S = diag(1,1,-1), R_unity = S R_world S. No negative root scale.
            return new Quaternion(-x, -y, z, w).normalized;
        }
    }
}
