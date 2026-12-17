using System;
using System.Linq;
using MotionTennis.Protocol.V04;
using MotionTennis.Presentation.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    // User-run imported-asset/coordinate regressions. Not executed by the agent.
    public sealed class PiMockRacketTests
    {
        [TestCase(true,0f)] [TestCase(false,0f)] [TestCase(true,180f)] [TestCase(false,180f)]
        public void ImportedRacketFaceMatchesProtocolPoseThroughEitherGripAndCourtEnd(bool right,float heading)
        {
            var asset=EquipmentAssetView.LoadRacket(right?Team.A:Team.B);Assert.That(asset,Is.Not.Null);
            var instance=UnityEngine.Object.Instantiate(asset);var socket=new GameObject("Test socket");
            try
            {
                var art=instance.GetComponent<EquipmentAssetView>();Assert.That(art,Is.Not.Null);Assert.That(art.HasUsableBasis,Is.True);
                art.MountTo(socket.transform,right);
                var body=new Pose(new Vector3(3,.94f,-8),Quaternion.Euler(0,heading,0));
                var canonicalRotation=Quaternion.AngleAxis(37,new Vector3(.3f,.7f,.2f).normalized);
                var rotation=CourtSpace.ToUnityRotation(canonicalRotation.x,canonicalRotation.y,canonicalRotation.z,canonicalRotation.w);
                var face=CourtSpace.ToUnity(new WorldVector(right ? .48f : -.48f,.60f,-.24f));
                var target=RacketPoseMath.SocketForFace(body,face,rotation,art.FacingCorrection,
                    Vector3.Scale(art.transform.InverseTransformPoint(art.FaceCenter.position),art.transform.localScale),art.transform.localPosition,art.transform.localRotation);
                socket.transform.SetPositionAndRotation(target.position,target.rotation);
                Assert.That(Vector3.Distance(art.FaceCenter.position,body.position+body.rotation*face),Is.LessThan(.0002f));
                Assert.That(Vector3.Dot(art.FaceNormal,body.rotation*rotation*Vector3.back),Is.GreaterThan(.999f));
                Assert.That(Vector3.Distance(art.GripOrigin.position,art.FaceCenter.position),Is.GreaterThan(.4f),"The grip must not be mistaken for the wire's string-bed centre.");
                Assert.That(instance.transform.localScale,Is.EqualTo(Vector3.one));
            }
            finally { UnityEngine.Object.DestroyImmediate(instance);UnityEngine.Object.DestroyImmediate(socket); }
        }
        [Test] public void NewEndpointHasNoInventedPoseOrActiveVisualFrame()
        {
            using(var endpoint=new PiUnityServer(Guid.NewGuid().ToByteArray()))
            {
                var frame=endpoint.CaptureRacketVisualFrame();Assert.That(frame.Active,Is.False);Assert.That(frame.SourceSession,Is.EqualTo(Guid.Empty));
                for(int i=0;i<4;i++)Assert.That(frame.ForSlot(i).HasPose,Is.False);
            }
        }
        [Test] public void CourtPreviewRetainsTwoCamerasAndOneBallWorld()
        {
            var scene=EditorSceneManager.OpenPreviewScene(PiMockSceneBuilder.CourtScenePath);
            try
            {
                var roots=scene.GetRootGameObjects();
                Assert.That(roots.SelectMany(r=>r.GetComponentsInChildren<PiMockRacketPresentation>(true)).Count(),Is.EqualTo(1));
                var worlds=roots.SelectMany(r=>r.GetComponentsInChildren<SharedMatchWorld>(true)).ToArray();
                Assert.That(worlds.Length,Is.EqualTo(1));Assert.That(worlds[0].Cameras.Length,Is.EqualTo(2));
                Assert.That(worlds[0].AvatarRoots.Length,Is.EqualTo(4));Assert.That(worlds[0].BallRoot,Is.Not.Null);
                Assert.That(roots.SelectMany(r=>r.GetComponentsInChildren<AudioListener>(true)).Count(),Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
