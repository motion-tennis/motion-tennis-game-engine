using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Editor
{
    // Offline review captures use URP render requests; normal play uses the three configured cameras.
    [InitializeOnLoad]
    public static class SplitScreenReview
    {
        private const string RunKey = "MotionTennis.SplitCapture";
        private static int index, waitUntil = -1;
        private static readonly MockFixture[] Fixtures = { MockFixture.Rally, MockFixture.EndChange, MockFixture.HighBall, MockFixture.Paused };
        private static readonly List<CaptureRecord> Records = new List<CaptureRecord>();
        static SplitScreenReview() { EditorApplication.update += Update; }

        [MenuItem("Motion Tennis/Split Screen/Verify and Capture Both Resolutions")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before starting the capture review."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(SplitScreenBuilder.ScenePath);
            SessionState.SetBool(RunKey, true); index = 0; waitUntil = -1; Records.Clear();
            EditorApplication.EnterPlaymode();
        }
        private static void Update()
        {
            if (!SessionState.GetBool(RunKey, false) || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            try
            {
                var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>();
                if (shell == null || shell.LastFrame == null) return;
                if (waitUntil < 0)
                {
                    shell.SelectFixture(Fixtures[index / 2]);
                    waitUntil = Time.frameCount + 3; return;
                }
                if (Time.frameCount < waitUntil) return;
                Capture(shell, index % 2 == 0 ? 1920 : 1280, index % 2 == 0 ? 1080 : 720, Fixtures[index / 2]);
                index++; waitUntil = -1;
                if (index < 8) return;
                Directory.CreateDirectory("Design/SplitScreen-Previews");
                File.WriteAllText("Design/SplitScreen-Previews/verification.json", JsonUtility.ToJson(new CaptureReport { Captures = Records.ToArray() }, true));
                SessionState.SetBool(RunKey, false);
                Debug.Log("Motion Tennis split-screen review: 8 real URP captures; both resolutions, all avatar/ball frustums and UI bounds verified. See Design/SplitScreen-Previews/verification.json.");
                EditorApplication.ExitPlaymode();
            }
            catch (Exception e) { SessionState.SetBool(RunKey, false); Debug.LogException(e); EditorApplication.ExitPlaymode(); }
        }
        private static void Capture(PresentationShell shell, int width, int height, MockFixture fixture)
        {
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            var scaler = canvas.GetComponent<CanvasScaler>(); var output = canvas.worldCamera;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; target.Create();
            var oldTarget = output.targetTexture; var oldActive = RenderTexture.active;
            try
            {
                output.targetTexture = target; scaler.enabled = false; canvas.scaleFactor = width / 1920f;
                Canvas.ForceUpdateCanvases();
                var display = UnityEngine.Object.FindFirstObjectByType<SplitScreenDisplay>(); display.RefreshTargets();
                shell.World.RefreshForReview();
                foreach (var rig in shell.World.Cameras)
                {
                    Require(ReferenceEquals(rig.LastFrame, shell.LastFrame), "Both cameras must receive the shell's exact frame.");
                    CheckFrustum(rig.Camera, shell.World.BallRoot.position);
                    var bounds = shell.World.BallRoot.GetComponent<MeshRenderer>().bounds;
                    var left = rig.Camera.WorldToScreenPoint(bounds.center - rig.transform.right * bounds.extents.x);
                    var right = rig.Camera.WorldToScreenPoint(bounds.center + rig.transform.right * bounds.extents.x);
                    Require(Vector3.Distance(left, right) >= 3.9f, "Shared ball proxy must project to at least four pixels in both views.");
                    foreach (var root in shell.World.AvatarRoots) { CheckFrustum(rig.Camera, root.position); CheckFrustum(rig.Camera, root.position + Vector3.up * 1.95f); }
                    Render(rig.Camera, rig.Camera.targetTexture);
                }
                CheckBounds(shell.Bindings.Score.rectTransform, output, width, height);
                CheckBounds(shell.Bindings.MatchBack.GetComponent<RectTransform>(), output, width, height);
                CheckBounds(shell.Bindings.Event.rectTransform, output, width, height);
                foreach (var image in display.Viewports) CheckBounds(image.rectTransform, output, width, height);
                foreach (var button in shell.Bindings.FixtureButtons) CheckBounds(button.GetComponent<RectTransform>(), output, width, height);
                if (shell.Bindings.ErrorBanner.activeSelf) CheckBounds(shell.Bindings.Error.rectTransform, output, width, height);
                Render(output, target);
                RenderTexture.active = target;
                var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                Directory.CreateDirectory("Design/SplitScreen-Previews");
                string path = "Design/SplitScreen-Previews/" + fixture.ToString().ToLowerInvariant() + "-" + width + "x" + height + ".png";
                File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
                Records.Add(new CaptureRecord { Fixture = fixture.ToString(), Width = width, Height = height,
                    ViewWidth = shell.World.Cameras[0].Camera.targetTexture.width, ViewHeight = shell.World.Cameras[0].Camera.targetTexture.height,
                    StateVersion = shell.LastFrame.Snapshot.StateVersion.ToString(), TeamANear = shell.World.Cameras[0].IsNearEnd,
                    FovA = shell.World.Cameras[0].Camera.fieldOfView, FovB = shell.World.Cameras[1].Camera.fieldOfView,
                    FrameShared = true, AvatarAndBallFrustums = true, UiBounds = true, Path = path });
            }
            finally
            {
                output.targetTexture = oldTarget; RenderTexture.active = oldActive; scaler.enabled = true;
                target.Release(); UnityEngine.Object.DestroyImmediate(target);
            }
        }
        private static void Render(Camera camera, RenderTexture target)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "Installed URP must support the single-camera capture request.");
            RenderPipeline.SubmitRenderRequest(camera, request);
        }
        private static void CheckFrustum(Camera camera, Vector3 world)
        {
            var p = camera.WorldToViewportPoint(world);
            Require(p.z > camera.nearClipPlane && p.x >= .025f && p.x <= .975f && p.y >= .025f && p.y <= .975f, camera.name + " clips a player or ball.");
        }
        private static void CheckBounds(RectTransform rect, Camera camera, int width, int height)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(camera, corner);
                Require(p.x >= -1 && p.y >= -1 && p.x <= width + 1 && p.y <= height + 1, rect.name + " escapes the output bounds.");
            }
        }
        private static void Require(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); }
        [Serializable] private sealed class CaptureReport { public string Source = "Unity 6000.2.0f1 / URP 17.2.0 / live fixture presentation"; public CaptureRecord[] Captures; }
        [Serializable] private sealed class CaptureRecord
        { public string Fixture, StateVersion, Path; public int Width, Height, ViewWidth, ViewHeight; public float FovA, FovB; public bool TeamANear, FrameShared, AvatarAndBallFrustums, UiBounds; }
    }
}
