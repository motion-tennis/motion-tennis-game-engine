using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Editor
{
    public static class InGameHudBuilder
    {
        public const string ScenePath = "Assets/MotionTennis/Scenes/MotionTennisHUD.unity";
        private const string Root = "Assets/MotionTennis/";
        private const string Prefabs = Root + "Prefabs/UI/HUD/";
        private static MotionTennisTheme theme;
        private static Sprite rounded;
        [MenuItem("Motion Tennis/HUD/Create In-Game HUD")]
        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Prefabs); AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
            theme = AssetDatabase.LoadAssetAtPath<MotionTennisTheme>(Root + "UI/Theme/Courtside.asset");
            rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "UI/Art/RoundedPanel.png");
            var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>(); var b = shell.Bindings;
            var parent = b.Screens[2].transform;
            var display = b.Screens[2].GetComponent<SplitScreenDisplay>(); var images = new RawImage[2];
            var views = new InGameHudBindings { Teams = new TeamHudBindings[2] };
            var area = parent.Find("Two Team Viewports").GetComponent<RectTransform>(); Stretch(area, 0, 104, 0, 184);
            for (int i = 0; i < 2; i++)
            {
                var previous = display.Viewports[i]; var viewport = previous.rectTransform;
                foreach (Transform child in viewport.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
                UnityEngine.Object.DestroyImmediate(previous);
                var world = Rect("World Render / unobstructed", viewport); world.anchorMin = new Vector2(.18f, 0); world.anchorMax = new Vector2(.82f, 1); world.offsetMin = world.offsetMax = Vector2.zero;
                images[i] = world.gameObject.AddComponent<RawImage>(); images[i].raycastTarget = false;
                var left = Rect("Team " + (i == 0 ? "A" : "B") + " Status Sidebar", viewport); left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(.18f, 1); left.offsetMin = left.offsetMax = Vector2.zero; Fill(left, theme.Ink);
                var t = new TeamHudBindings { WorldImage = world };
                var stripe = Rect("Team stripe", left); Place(stripe, 0, 0, 8, 392); Fill(stripe, i == 0 ? theme.TeamA : theme.TeamB);
                t.TeamLabel = Text(left, "Team label", i == 0 ? "Team A / NEAR" : "Team B / FAR", 24, 14, 294, 40, 26, theme.Paper);
                t.SlotOne = Text(left, "First slot", i == 0 ? "A1 [F] Swing\nReady" : "B1 [K] Swing\nReady", 24, 65, 294, 68, 23, theme.Paper);
                t.SlotTwo = Text(left, "Second slot", i == 0 ? "A2 [G] Swing\nReady" : "B2 [L] Swing\nReady", 24, 145, 294, 68, 23, theme.Paper);
                t.Server = Text(left, "Active server and attempt", "SERVER A1\n1st Serve", 24, 232, 294, 64, 23, theme.Primary);
                t.InputHint = Text(left, "Serve input hint", "Press F to Toss", 24, 310, 294, 68, 22, theme.Paper);
                (i == 0 ? b.TeamA : b.TeamB).Configure(i == 0 ? Team.A : Team.B, t.TeamLabel);
                var right = Rect("Team timing feedback", viewport); right.anchorMin = new Vector2(.82f, 0); right.anchorMax = Vector2.one; right.offsetMin = right.offsetMax = Vector2.zero; Fill(right, theme.Ink);
                Text(right, "Feedback role", "SWING TIMING", 20, 20, 304, 36, 22, theme.Primary);
                t.Timing = Text(right, "Timing result", "", 20, 80, 304, 124, 32, theme.Paper);
                Text(right, "Feedback boundary", "Timing feedback is\nseparate from a\ntennis point result.", 20, 254, 304, 110, 22, theme.Paper);
                var contact = Rect("Practice contact indicator", world); Place(contact, 0, 0, 64, 64); Fill(contact, theme.Primary);
                var progress = contact.GetComponent<Image>(); progress.type = Image.Type.Filled; progress.fillMethod = Image.FillMethod.Radial360;
                var outline = contact.gameObject.AddComponent<Outline>(); outline.effectColor = theme.Ink; outline.effectDistance = new Vector2(2, -2);
                t.ContactIndicator = contact; t.ContactProgress = progress;
                var landing = Rect("Practice landing marker", world); Place(landing, 0, 0, 22, 22);
                var horizontal = Rect("Landing cross horizontal", landing); Place(horizontal, 0, 9, 22, 4); Fill(horizontal, theme.Primary);
                var vertical = Rect("Landing cross vertical", landing); Place(vertical, 9, 0, 4, 22); Fill(vertical, theme.Primary);
                t.LandingMarker = landing; contact.gameObject.SetActive(false); landing.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(left.gameObject, Prefabs + (i == 0 ? "TeamAStatus" : "TeamBStatus") + ".prefab");
                PrefabUtility.SaveAsPrefabAsset(right.gameObject, Prefabs + (i == 0 ? "TeamATiming" : "TeamBTiming") + ".prefab");
                views.Teams[i] = t;
            }
            display.Configure(shell.World.Cameras.Select(r => r.Camera).ToArray(), images);
            b.Event.gameObject.SetActive(false); b.SnapshotIdentity.gameObject.SetActive(false);
            var oldDetails = parent.Find("Details"); if (oldDetails != null) UnityEngine.Object.DestroyImmediate(oldDetails.gameObject);
            var oldTip = parent.Find("Optional Training Tip"); if (oldTip != null) UnityEngine.Object.DestroyImmediate(oldTip.gameObject);
            b.InputHint.transform.SetParent(parent, false); b.InputHint.gameObject.SetActive(false);
            UnityEngine.Object.DestroyImmediate(b.FixtureToolbar); b.FixtureButtons = Array.Empty<Button>();
            views.PointFeedback = Text(parent, "Shared match event / not timing", "", 24, 970, 1872, 36, 26, theme.Paper);
            var toolbar = Rect("HUD preview controls", parent); Place(toolbar, 24, 1014, 1872, 54); b.FixtureToolbar = toolbar.gameObject;
            views.Previous = Button(toolbar, "Previous", 0, 0, 160, 54);
            views.FixtureLabel = Text(toolbar, "Preview fixture", "LOCAL PREVIEW / Ready", 184, 10, 620, 40, 25, theme.Primary);
            views.Next = Button(toolbar, "Next", 810, 0, 140, 54);
            views.Practice = Button(toolbar, "Timing Practice", 974, 0, 380, 54);
            views.Cues = Button(toolbar, "Toggle Practice Cues", 1378, 0, 494, 54);
            views.Details = Button(parent, "Details", 1420, 18, 140, 62);
            var diagnostics = Rect("Optional HUD diagnostics", parent); Place(diagnostics, 1080, 110, 810, 364); Fill(diagnostics, theme.Ink); views.Diagnostics = diagnostics.gameObject;
            views.DiagnosticsText = Text(diagnostics, "Provider diagnostics", "Latency: Unavailable / Battery: Unavailable", 24, 24, 762, 252, 25, theme.Paper);
            views.HideDetails = Button(diagnostics, "Hide Details", 24, 282, 360, 62);
            PrefabUtility.SaveAsPrefabAsset(diagnostics.gameObject, Prefabs + "DiagnosticsPanel.prefab"); diagnostics.gameObject.SetActive(false);
            var preferences = UnityEngine.Object.FindFirstObjectByType<MenuPreferences>();
            b.Screens[2].AddComponent<InGameHud>().Configure(shell, preferences, views);
            shell.PreviewProvider.ConfigureHudPreview(true); EditorUtility.SetDirty(shell.PreviewProvider); EditorUtility.SetDirty(shell);
            SetLayer(b.Screens[2], 5); EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets(); Debug.Log("Motion Tennis HUD created: shared provider score/events, unobstructed team views, server-only keyboard toss and local simulation-time practice cues.");
        }
        private static Button Button(Transform parent, string label, float x, float y, float w, float h)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/FirstUse/MenuButton.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); go.name = label; Place(go.GetComponent<RectTransform>(), x, y, w, h);
            var t = go.GetComponentInChildren<TMP_Text>(); t.text = label; t.fontSize = 24; t.richText = false; return go.GetComponent<Button>();
        }
        private static TMP_Text Text(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color)
        {
            var r = Rect(name, parent); Place(r, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = theme.Font; t.text = text; t.fontSize = size; t.color = color; t.fontStyle = FontStyles.Bold; t.raycastTarget = false; t.richText = false;
            return t;
        }
        private static RectTransform Rect(string name, Transform parent) { var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); r.gameObject.layer = 5; return r; }
        private static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
        private static void Stretch(RectTransform r, float l, float t, float right, float b) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-right, -t); }
        private static void Fill(RectTransform r, Color color) { var i = r.gameObject.AddComponent<Image>(); i.sprite = rounded; i.type = Image.Type.Sliced; i.color = color; i.raycastTarget = false; }
        private static void SetLayer(GameObject go, int layer) { go.layer = layer; foreach (Transform child in go.transform) SetLayer(child.gameObject, layer); }
    }
}
