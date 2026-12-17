using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Editor
{
    [InitializeOnLoad]
    public static class InGameHudReview
    {
        private const string Key = "MotionTennis.HudReview";
        private static readonly HudFixture[] Fixtures = { HudFixture.Ready, HudFixture.ServeToss, HudFixture.ServeTiming, HudFixture.SecondServe,
            HudFixture.Rally, HudFixture.Deuce, HudFixture.Advantage, HudFixture.TieBreak, HudFixture.Fault, HudFixture.Let, HudFixture.TechnicalPause,
            HudFixture.PointTeamA, HudFixture.GoodTiming, HudFixture.TooEarly, HudFixture.TooLate, HudFixture.Practice, HudFixture.Disconnected, HudFixture.Stale, HudFixture.TrackingLost };
        private static int index, waitUntil = -1;
        static InGameHudReview() { EditorApplication.update += Update; }
        [MenuItem("Motion Tennis/HUD/Verify and Capture HUD Fixtures")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before the HUD review."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(InGameHudBuilder.ScenePath); SessionState.SetBool(Key, true); index = 0; waitUntil = -1; EditorApplication.EnterPlaymode();
        }
        private static void Update()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            try
            {
                var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>();
                if (shell == null || shell.LastFrame == null) return;
                if (shell.Screen == ShellScreen.Start)
                { shell.Bindings.LocalPreview.onClick.Invoke(); return; }
                if (shell.Screen == ShellScreen.Lobby)
                { shell.Lobby.SelectFixture(LobbyFixture.FourReady); shell.Lobby.RequestStart(); return; }
                var hud = UnityEngine.Object.FindFirstObjectByType<InGameHud>(); if (hud == null) return;
                shell.PreviewProvider.ManualPreviewClock = true; hud.ReviewFeedbackSeconds = 0;
                var prefs = UnityEngine.Object.FindFirstObjectByType<MenuPreferences>();
                if (!SessionState.GetBool(Key + ".prefsStored", false))
                {
                    SessionState.SetBool(Key + ".oldCues", prefs.TrainingCues); SessionState.SetBool(Key + ".prefsStored", true); prefs.SetTrainingCues(true);
                }
                if (waitUntil < 0)
                {
                    hud.SelectFixture(Fixtures[index / 2]);
                    if (Fixtures[index / 2] == HudFixture.Practice) shell.PreviewProvider.HudSimulation.Advance(1.3);
                    // Capture a deterministic provider sample at both sizes, independent of Editor repaint time.
                    shell.PreviewProvider.PreviewPlaybackActive = false; waitUntil = Time.frameCount + 3; return;
                }
                shell.PreviewProvider.PreviewPlaybackActive = false;
                if (Time.frameCount < waitUntil) return;
                Capture(shell, hud, Fixtures[index / 2], index % 2 == 0 ? 1920 : 1280, index % 2 == 0 ? 1080 : 720);
                index++; waitUntil = -1;
                if (index < Fixtures.Length * 2) return;
                Directory.CreateDirectory("Design/HUD-Previews");
                File.WriteAllText("Design/HUD-Previews/verification.txt", "Unity 6000.2.0f1 / URP 17.2.0\n38 real HUD renders at 1920x1080 and 1280x720.\nChecked UI bounds/TMP overflow, shared frame identity, feet/head/ball frustums, warning persistence and provider-only score formatting.\nPractice markers read frozen local provider simulation samples. No hardware or real contact prediction is verified.\n");
                Finish(prefs); Debug.Log("Motion Tennis HUD review: 38 renders passed HUD bounds, text overflow, shared frame and court/ball visibility checks.");
            }
            catch (Exception e) { Debug.LogException(e); Finish(UnityEngine.Object.FindFirstObjectByType<MenuPreferences>()); }
        }
        private static void Finish(MenuPreferences prefs)
        {
            SessionState.SetBool(Key, false);
            if (prefs != null && SessionState.GetBool(Key + ".prefsStored", false)) prefs.SetTrainingCues(SessionState.GetBool(Key + ".oldCues", true));
            SessionState.SetBool(Key + ".prefsStored", false); EditorApplication.ExitPlaymode();
        }
        private static void Capture(PresentationShell shell, InGameHud hud, HudFixture fixture, int width, int height)
        {
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(); var scaler = canvas.GetComponent<CanvasScaler>(); var output = canvas.worldCamera;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; target.Create();
            var old = output.targetTexture; var active = RenderTexture.active;
            try
            {
                output.targetTexture = target; scaler.enabled = false; canvas.scaleFactor = width / 1920f; Canvas.ForceUpdateCanvases();
                shell.Bindings.Screens[2].GetComponent<SplitScreenDisplay>().RefreshTargets(); shell.World.RefreshForReview(); hud.Refresh();
                foreach (var t in hud.GetComponentsInChildren<TMP_Text>())
                {
                    t.ForceMeshUpdate(); Bounds(t.rectTransform, output, width, height);
                    if (t.isTextOverflowing) throw new InvalidOperationException("HUD text overflows: " + t.name + " / " + t.text);
                }
                foreach (var c in hud.GetComponentsInChildren<Selectable>()) Bounds(c.GetComponent<RectTransform>(), output, width, height);
                if (shell.Bindings.Score.text != HudText.Score(shell.LastFrame.Snapshot, shell.LastFrame.Hud)) throw new InvalidOperationException("HUD score differs from provider data.");
                foreach (var rig in shell.World.Cameras)
                {
                    if (!ReferenceEquals(rig.LastFrame, hud.LastFrame)) throw new InvalidOperationException("Team cameras and HUD must share one frame.");
                    Frustum(rig.Camera, shell.World.BallRoot.position);
                    foreach (var avatar in shell.World.AvatarRoots) { Frustum(rig.Camera, avatar.position); Frustum(rig.Camera, avatar.position + Vector3.up * 1.95f); }
                    Render(rig.Camera, rig.Camera.targetTexture);
                }
                if ((fixture == HudFixture.TechnicalPause || fixture == HudFixture.Disconnected || fixture == HudFixture.Stale || fixture == HudFixture.TrackingLost) && string.IsNullOrEmpty(shell.VisibleError))
                    throw new InvalidOperationException("Essential warning is hidden.");
                Render(output, target); RenderTexture.active = target;
                var image = new Texture2D(width, height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                Directory.CreateDirectory("Design/HUD-Previews"); File.WriteAllBytes("Design/HUD-Previews/" + fixture.ToString().ToLowerInvariant() + "-" + width + "x" + height + ".png", image.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(image);
            }
            finally { output.targetTexture = old; RenderTexture.active = active; scaler.enabled = true; target.Release(); UnityEngine.Object.DestroyImmediate(target); }
        }
        private static void Render(Camera camera, RenderTexture target)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("URP render request unavailable."); RenderPipeline.SubmitRenderRequest(camera, request);
        }
        private static void Frustum(Camera camera, Vector3 world)
        {
            var p = camera.WorldToViewportPoint(world);
            if (p.z <= 0 || p.x < .025f || p.x > .975f || p.y < .025f || p.y > .975f) throw new InvalidOperationException("HUD court image clips a player or ball.");
        }
        private static void Bounds(RectTransform rect, Camera camera, int width, int height)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            { var p = RectTransformUtility.WorldToScreenPoint(camera, corner); if (p.x < -1 || p.y < -1 || p.x > width + 1 || p.y > height + 1) throw new InvalidOperationException("HUD element escapes output: " + rect.name); }
        }
    }
}
