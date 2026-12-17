using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MotionTennis.Presentation.Editor
{
    public static class CourtReviewRenderer
    {
        [MenuItem("Motion Tennis/Court/Render Review Images")]
        public static void Render()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Render art review images outside Play mode.");
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != CourtVenueBuilder.ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(CourtVenueBuilder.ScenePath);
            }
            var review = UnityEngine.Object.FindFirstObjectByType<CourtReviewViews>();
            if (review == null) throw new InvalidOperationException("The court art review scene is required.");
            Directory.CreateDirectory("Design/Court-Previews");
            var a = Capture(review.Views[0],1920,540);
            var b = Capture(review.Views[1],1920,540);
            File.WriteAllBytes("Design/Court-Previews/team-a-1920x540.png",a.EncodeToPNG());
            File.WriteAllBytes("Design/Court-Previews/team-b-1920x540.png",b.EncodeToPNG());
            var combined = new Texture2D(1920,1080,TextureFormat.RGB24,false);
            combined.SetPixels(0,540,1920,540,a.GetPixels()); combined.SetPixels(0,0,1920,540,b.GetPixels()); combined.Apply();
            File.WriteAllBytes("Design/Court-Previews/two-team-review-1920x1080.png",combined.EncodeToPNG());
            var overhead = Capture(review.Views[2],1400,1400);
            File.WriteAllBytes("Design/Court-Previews/overhead-layout.png",overhead.EncodeToPNG());
            foreach (var texture in new[] {a,b,combined,overhead}) UnityEngine.Object.DestroyImmediate(texture);
            foreach (int i in new[] {0,1})
            {
                var texture = Capture(review.Views[i],1280,360);
                File.WriteAllBytes("Design/Court-Previews/team-"+(i==0?"a":"b")+"-1280x360.png",texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }
            Debug.Log("Court review images rendered from the real Unity meshes into Design/Court-Previews. Team A is above Team B in the combined review; this is not the production split-screen client.");
        }

        private static Texture2D Capture(Camera camera, int width, int height)
        {
            var target = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32) { antiAliasing=4 };
            target.Create();
            var oldTarget = RenderTexture.active;
            float oldAspect = camera.aspect;
            camera.aspect = (float)width/height;
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination=target };
                if (!RenderPipeline.SupportsRenderRequest(camera,request))
                    throw new InvalidOperationException("This render pipeline does not support the installed URP single-camera request.");
                RenderPipeline.SubmitRenderRequest(camera,request);
                RenderTexture.active = target;
                var texture = new Texture2D(width,height,TextureFormat.RGB24,false);
                texture.ReadPixels(new Rect(0,0,width,height),0,0); texture.Apply();
                return texture;
            }
            finally
            {
                camera.aspect = oldAspect; RenderTexture.active = oldTarget;
                target.Release(); UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
