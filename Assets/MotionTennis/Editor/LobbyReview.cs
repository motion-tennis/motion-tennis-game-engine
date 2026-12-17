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
    public static class LobbyReview
    {
        private const string Key = "MotionTennis.LobbyCapture";
        private static readonly string[] Names = { "empty", "four-ready", "three-ready", "duplicate", "rejected-confirmation", "disconnect", "reconnect", "workflow", "confirmation-details", "mock-lab", "reassignment", "connected-unavailable" };
        private static int index, waitUntil = -1;
        static LobbyReview() { EditorApplication.update += Update; }
        [MenuItem("Motion Tennis/Lobby/Verify and Capture Lobby Fixtures")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before reviewing lobby fixtures."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(LobbyBuilder.ScenePath); SessionState.SetBool(Key, true); index = 0; waitUntil = -1; EditorApplication.EnterPlaymode();
        }
        private static void Update()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            try
            {
                var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>();
                var view = UnityEngine.Object.FindFirstObjectByType<LobbyPresenter>(FindObjectsInactive.Include);
                if (shell == null || view == null || shell.LastFrame == null && shell.Mode != SessionMode.ConnectedSession) return;
                if (waitUntil < 0)
                {
                    if (shell.Screen != ShellScreen.Lobby) shell.Bindings.LocalPreview.onClick.Invoke();
                    var lobby = shell.Lobby; int phase = index / 2;
                    if (view.DialogOpen) view.Back();
                    if (phase >= 1 && phase <= 7) lobby.SelectFixture((LobbyFixture)(phase - 1));
                    if (phase == 8 || phase == 9)
                    {
                        lobby.SelectFixture(LobbyFixture.Workflow); lobby.SelectSlot(PlayerSlot.A1);
                        if (phase == 8)
                        {
                            lobby.Submit(LobbyCommandKind.AdvanceMockStep); lobby.Submit(LobbyCommandKind.AdvanceMockStep); view.OpenDialog(LobbyDialog.Details);
                        }
                        else view.OpenDialog(LobbyDialog.SetupLab);
                    }
                    if (phase == 10) { lobby.SelectFixture(LobbyFixture.ThreeReady); lobby.SelectSlot(PlayerSlot.A1); view.OpenDialog(LobbyDialog.Reassign); }
                    if (phase == 11) { shell.SetSessionMode(SessionMode.ConnectedSession); lobby.Poll(); }
                    waitUntil = Time.frameCount + 3; return;
                }
                if (Time.frameCount < waitUntil) return;
                view.Refresh(); Capture(view, shell, Names[index / 2], index % 2 == 0 ? 1920 : 1280, index % 2 == 0 ? 1080 : 720);
                index++; waitUntil = -1;
                if (index < Names.Length * 2) return;
                Directory.CreateDirectory("Design/Lobby-Previews");
                File.WriteAllText("Design/Lobby-Previews/verification.txt", "Unity 6000.2.0f1 / URP 17.2.0\n24 real UI captures at 1920x1080 and 1280x720.\nAll active text/control bounds and TMP overflow checked.\nFour-ready is eligible; other setup and failure fixtures remain ineligible. Connected mode has no mock fallback.\nMock setup fixtures are synthetic and establish no hardware evidence.\n");
                SessionState.SetBool(Key, false); Debug.Log("Motion Tennis lobby review: 24 fixture captures passed UI bounds, text overflow and start-gate checks."); EditorApplication.ExitPlaymode();
            }
            catch (Exception e) { SessionState.SetBool(Key, false); Debug.LogException(e); EditorApplication.ExitPlaymode(); }
        }
        private static void Capture(LobbyPresenter view, PresentationShell shell, string name, int width, int height)
        {
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(); var scaler = canvas.GetComponent<CanvasScaler>(); var camera = canvas.worldCamera;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; target.Create();
            var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target; scaler.enabled = false; canvas.scaleFactor = width / 1920f; Canvas.ForceUpdateCanvases();
                foreach (var text in view.GetComponentsInChildren<TMP_Text>())
                {
                    text.ForceMeshUpdate(); Bounds(text.rectTransform, camera, width, height);
                    if (text.isTextOverflowing) throw new InvalidOperationException("Lobby text overflows: " + text.name + " / " + text.text);
                }
                foreach (var selectable in view.GetComponentsInChildren<Selectable>()) Bounds(selectable.GetComponent<RectTransform>(), camera, width, height);
                if (view.Bindings.Start.interactable != (name == "four-ready")) throw new InvalidOperationException("Unexpected lobby start eligibility: " + name);
                if (name == "connected-unavailable" && (shell.Lobby.Snapshot != null || shell.LastFrame != null || string.IsNullOrEmpty(shell.VisibleError)))
                    throw new InvalidOperationException("Connected mode must fail visibly without either adapter and must not fall back to a mock.");
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("URP single-camera render request unavailable.");
                RenderPipeline.SubmitRenderRequest(camera, request); RenderTexture.active = target;
                var image = new Texture2D(width, height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                Directory.CreateDirectory("Design/Lobby-Previews"); File.WriteAllBytes("Design/Lobby-Previews/" + name + "-" + width + "x" + height + ".png", image.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(image);
            }
            finally { camera.targetTexture = oldTarget; RenderTexture.active = oldActive; scaler.enabled = true; target.Release(); UnityEngine.Object.DestroyImmediate(target); }
        }
        private static void Bounds(RectTransform rect, Camera camera, int width, int height)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(camera, corner);
                if (p.x < -1 || p.y < -1 || p.x > width + 1 || p.y > height + 1) throw new InvalidOperationException("Lobby element escapes output bounds: " + rect.name);
            }
        }
    }
}
