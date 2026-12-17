using UnityEngine;

namespace MotionTennis.Presentation
{
    public static class RacketPoseMath
    {
        // After the explicit RH -> LH reflection: pose +Y is the shaft, -Z is
        // the face normal. The art frame uses +Z shaft, +Y face normal, +X across.
        // This is a proper -90 degree X rotation, not a reflected mesh/negative scale.
        public static readonly Quaternion ArtToPose=new Quaternion(-.70710678f,0,0,.70710678f);

        // The wire origin is the STRING-BED CENTRE, while the mesh root is at the GRIP.
        // Invert the actual imported mount/face offsets instead of placing the grip at the centre.
        public static Pose SocketForFace(Pose body,Vector3 localFace,Quaternion localPoseRotation,
            Quaternion assetFacing,Vector3 faceInAsset,Vector3 assetInSocket,Quaternion assetMountRotation)
        {
            Quaternion assetRotation=body.rotation*localPoseRotation*ArtToPose*assetFacing;
            Quaternion socketRotation=assetRotation*Quaternion.Inverse(assetMountRotation);
            Vector3 faceInSocket=assetInSocket+assetMountRotation*faceInAsset;
            return new Pose(body.position+body.rotation*localFace-socketRotation*faceInSocket,socketRotation);
        }
    }
}
