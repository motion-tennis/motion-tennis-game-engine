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
    public static class StartInterfaceReview
    {
        private const string RunKey = "MotionTennis.FirstUseCapture";
        private static readonly string[] Names = { "start", "keyboard-setup", "how-to-play", "settings", "connected-unavailable", "lobby" };
        private static int index, waitUntil = -1;
        static StartInterfaceReview() { EditorApplication.update += Update; }
        [MenuItem("Motion Tennis/Start Interface/Verify and Capture First-Use Flow")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before starting the first-use review."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(StartInterfaceBuilder.ScenePath);
            SessionState.SetBool(RunKey, true); index = 0; waitUntil = -1; EditorApplication.EnterPlaymode();
        }
        private static void Update()
        {
            if (!SessionState.GetBool(RunKey, false) || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            try
            {
                var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>();
                var menu = UnityEngine.Object.FindFirstObjectByType<StartInterface>(FindObjectsInactive.Include);
                if (shell == null || shell.LastFrame == null && shell.Mode != SessionMode.ConnectedSession || menu == null) return;
                if (waitUntil < 0)
                {
                    int screen = index / 2;
                    if (screen == 4) { menu.Bindings.Connected.onClick.Invoke(); menu.Open(FirstUsePanel.Connected, false); }
                    else if (screen == 5) menu.StartLocalPreview();
                    else menu.Open((FirstUsePanel)screen, false);
                    waitUntil = Time.frameCount + 3; return;
                }
                if (Time.frameCount < waitUntil) return;
                Capture(shell, menu, Names[index / 2], index % 2 == 0 ? 1920 : 1280, index % 2 == 0 ? 1080 : 720);
                index++; waitUntil = -1;
                if (index < 12) return;
                Directory.CreateDirectory("Design/Start-Previews");
                File.WriteAllText("Design/Start-Previews/verification.txt", "Unity 6000.2.0f1 / URP 17.2.0\n12 real UI renders at 1920x1080 and 1280x720.\nChecked active first-use text bounds/overflow, all menu controls, Local Preview lobby and absent connected provider.\nStatic court background is a render of the delivered court, not a live match.\n");
                SessionState.SetBool(RunKey, false); Debug.Log("Motion Tennis first-use review: 12 captures passed text/control bounds and overflow checks at both resolutions.");
                EditorApplication.ExitPlaymode();
            }
            catch (Exception e) { SessionState.SetBool(RunKey, false); Debug.LogException(e); EditorApplication.ExitPlaymode(); }
        }
        private static void Capture(PresentationShell shell, StartInterface menu, string name, int width, int height)
        {
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(); var scaler = canvas.GetComponent<CanvasScaler>(); var camera = canvas.worldCamera;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; target.Create();
            var old = camera.targetTexture; var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target; scaler.enabled = false; canvas.scaleFactor = width / 1920f; Canvas.ForceUpdateCanvases();
                if (menu.gameObject.activeInHierarchy)
                {
                    foreach (var text in menu.GetComponentsInChildren<TMP_Text>())
                    {
                        text.ForceMeshUpdate(); CheckBounds(text.rectTransform, camera, width, height);
                        if (text.isTextOverflowing) throw new InvalidOperationException("First-use text overflows: " + text.name + " / " + text.text);
                    }
                    foreach (var control in menu.GetComponentsInChildren<Selectable>()) CheckBounds(control.GetComponent<RectTransform>(), camera, width, height);
                }
                if (name == "connected-unavailable" && (shell.LastFrame != null || string.IsNullOrEmpty(shell.VisibleError) || menu.Bindings.Connect.interactable))
                    throw new InvalidOperationException("The absent provider must be unavailable, visible and never replaced by a mock.");
                if (name == "lobby" && (shell.Screen != ShellScreen.Lobby || shell.Mode != SessionMode.LocalPreview))
                    throw new InvalidOperationException("The menu must reach the Local Preview lobby.");
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("Installed URP must support the UI capture request.");
                RenderPipeline.SubmitRenderRequest(camera, request); RenderTexture.active = target;
                var texture = new Texture2D(width, height, TextureFormat.RGB24, false); texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                Directory.CreateDirectory("Design/Start-Previews"); File.WriteAllBytes("Design/Start-Previews/" + name + "-" + width + "x" + height + ".png", texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            }
            finally { camera.targetTexture = old; RenderTexture.active = active; scaler.enabled = true; target.Release(); UnityEngine.Object.DestroyImmediate(target); }
        }
        private static void CheckBounds(RectTransform rect, Camera camera, int width, int height)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(camera, corner);
                if (p.x < -1 || p.y < -1 || p.x > width + 1 || p.y > height + 1) throw new InvalidOperationException("First-use element escapes output: " + rect.name);
            }
        }
    }
}
