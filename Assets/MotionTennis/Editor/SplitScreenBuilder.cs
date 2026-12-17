using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Editor
{
    public static class SplitScreenBuilder
    {
        public const string ScenePath = "Assets/MotionTennis/Scenes/MotionTennisSplitScreen.unity";
        private const string Root = "Assets/MotionTennis/";
        private static MotionTennisTheme theme;
        [MenuItem("Motion Tennis/Split Screen/Create Preview Scene")]
        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PresentationFoundationBuilder.ScenePath);
            theme = AssetDatabase.LoadAssetAtPath<MotionTennisTheme>(Root + "UI/Theme/Courtside.asset");
            var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>();
            var v = shell.Bindings;
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            var output = new GameObject("Presentation Output / UI only", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            output.tag = "MainCamera"; output.cullingMask = 1 << 5; output.depth = 100;
            output.clearFlags = CameraClearFlags.SolidColor; output.backgroundColor = theme.Paper;
            output.orthographic = true; output.orthographicSize = 5; output.nearClipPlane = .1f; output.farClipPlane = 100;
            output.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            output.GetUniversalAdditionalCameraData().renderShadows = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = output; canvas.planeDistance = 10;
            var oldMatch = v.Screens[2];
            var match = Rect("Match Screen / Shared Overlay", canvas.transform);
            Stretch(match, 0, 0, 0, 0); Panel(match, theme.Ink);
            v.Screens[2] = match.gameObject;
            v.Score.transform.SetParent(match, false); Place(v.Score.rectTransform, 515, 8, 890, 82); v.Score.fontSize = 30; v.Score.color = theme.Paper;
            Text(match, "Wordmark", "MOTION TENNIS", 28, 14, 475, 40, 30, theme.Paper);
            v.MatchMode = Text(match, "Preview mode", "LOCAL PREVIEW / FIXTURE DATA", 28, 57, 475, 32, 21, theme.Primary);
            v.MatchBack.transform.SetParent(match, false); Place(v.MatchBack.GetComponent<RectTransform>(), 1580, 18, 312, 62);
            v.MatchBack.GetComponentInChildren<TMP_Text>().fontSize = 26;
            var area = Rect("Two Team Viewports", match); Stretch(area, 0, 100, 0, 132);
            var images = new RawImage[2]; var rigs = new TeamCameraRig[2];
            var consumers = new[] { v.TeamA, v.TeamB };
            for (int i = 0; i < 2; i++)
            {
                var viewport = Rect("Team " + (i == 0 ? "A / Upper" : "B / Lower"), area);
                viewport.anchorMin = new Vector2(0, i == 0 ? .5f : 0); viewport.anchorMax = new Vector2(1, i == 0 ? 1 : .5f);
                viewport.offsetMin = new Vector2(0, 2); viewport.offsetMax = new Vector2(0, -2);
                images[i] = viewport.gameObject.AddComponent<RawImage>(); images[i].raycastTarget = false;
                var badge = Rect("Team Identity", viewport); Place(badge, 24, 14, 375, 56); Panel(badge, theme.Ink);
                var stripe = Rect("Team Color", badge); Place(stripe, 0, 0, 8, 56); Panel(stripe, i == 0 ? theme.TeamA : theme.TeamB);
                var label = Text(badge, "Team / Court End", "TEAM " + (i == 0 ? "A" : "B"), 20, 10, 345, 40, 28, theme.Paper);
                Text(viewport, "Player slots / Swing intents", i == 0 ? "A1  [F]     A2  [G]" : "B1  [K]     B2  [L]", 24, 75, 375, 40, 24, theme.Paper);
                var consumer = consumers[i]; consumer.Configure(i == 0 ? Team.A : Team.B, label);
                var camera = consumer.GetComponent<Camera>(); camera.tag = "Untagged";
                var listener = camera.GetComponent<AudioListener>(); if (listener != null) UnityEngine.Object.DestroyImmediate(listener);
                camera.cullingMask = ~(1 << 5); camera.depth = i; camera.enabled = false;
                camera.rect = new UnityEngine.Rect(0, 0, 1, 1); camera.nearClipPlane = .1f; camera.farClipPlane = 100;
                camera.backgroundColor = new Color(.72f, .81f, .78f); camera.clearFlags = CameraClearFlags.SolidColor;
                var data = camera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false;
                data.requiresColorOption = CameraOverrideOption.Off; data.requiresDepthOption = CameraOverrideOption.Off;
                rigs[i] = consumer.gameObject.AddComponent<TeamCameraRig>(); rigs[i].Configure(i == 0 ? Team.A : Team.B);
            }
            var display = match.gameObject.AddComponent<SplitScreenDisplay>(); display.Configure(consumers.Select(x => x.GetComponent<Camera>()).ToArray(), images);
            // Old match children are moved above before removing the obsolete placeholder hierarchy.
            v.SnapshotIdentity.transform.SetParent(match, false); Place(v.SnapshotIdentity.rectTransform, 600, 106, 850, 67);
            v.SnapshotIdentity.fontSize = 22; v.SnapshotIdentity.color = theme.Paper; v.SnapshotIdentity.gameObject.SetActive(false);
            var diagnostic = MakeButton(match, "Details", 1420, 18, 140, 62);
            UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(diagnostic.onClick, v.SnapshotIdentity.gameObject.SetActive, true);
            var hide = MakeButton(v.SnapshotIdentity.transform, "Hide", 650, 0, 140, 54);
            UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(hide.onClick, v.SnapshotIdentity.gameObject.SetActive, false);
            v.Event.transform.SetParent(match, false); Place(v.Event.rectTransform, 24, 954, 1872, 52); v.Event.color = theme.Paper; v.Event.fontSize = 21;
            UnityEngine.Object.DestroyImmediate(oldMatch);
            // The six fixture controls remain available on Results as well as Match.
            UnityEngine.Object.DestroyImmediate(v.FixtureToolbar);
            var toolbar = Rect("Local Preview Fixture Toolbar", canvas.transform); Place(toolbar, 24, 1009, 1872, 60);
            Panel(toolbar, theme.Ink); v.FixtureToolbar = toolbar.gameObject;
            var fixtureNames = new[] { "Ready", "Rally", "Paused", "End change", "Finished", "High ball" };
            v.FixtureButtons = new Button[6];
            for (int i = 0; i < 6; i++) v.FixtureButtons[i] = MakeButton(toolbar, fixtureNames[i], 248 * i, 3, 234, 54);
            v.InputHint.transform.SetParent(toolbar, false); Place(v.InputHint.rectTransform, 1490, 4, 365, 52);
            v.InputHint.fontSize = 18; v.InputHint.color = theme.Paper;
            v.ErrorBanner.transform.SetParent(canvas.transform, false); Place(v.ErrorBanner.GetComponent<RectTransform>(), 430, 104, 1060, 64);
            v.ErrorBanner.GetComponent<Image>().raycastTarget = false;
            Stretch(v.Error.rectTransform, 16, 6, 16, 6); v.Error.fontSize = 23;
            var courtObject = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Court/Court.prefab"));
            var court = courtObject.GetComponent<CourtAnchors>();
            var world = new GameObject("Shared Match World / No Simulation").AddComponent<SharedMatchWorld>();
            courtObject.transform.SetParent(world.transform, false);
            var roots = new Transform[4];
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "Prototype/CourtReview/ReviewPlayerProxy.asset");
            for (int i = 0; i < 4; i++)
            {
                roots[i] = new GameObject(((PlayerSlot)(i + 1)) + " Avatar Root").transform; roots[i].SetParent(world.transform, false);
                var visual = new GameObject("Visual / authored +Z forward"); visual.transform.SetParent(roots[i], false);
                // S maps canonical +Z forward to Unity -Z. This mesh was authored +Z forward.
                visual.transform.localRotation = Quaternion.Euler(0, 180, 0);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterials = new[] { Material(i < 2 ? "ReviewTeamA" : "ReviewTeamB"), Material("InkMetal"), Material("ReviewSkin"), Material("WarmLines") };
            }
            var ball = new GameObject("Shared Ball / Visual Radius Only", typeof(MeshFilter), typeof(MeshRenderer));
            ball.transform.SetParent(world.transform, false);
            ball.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "Prototype/CourtReview/ReviewBallVisualProxy.asset");
            ball.GetComponent<MeshRenderer>().sharedMaterial = Material("ReviewBall");
            world.Configure(court, roots, ball.transform, rigs); shell.ConfigureWorld(world);
            var sun = new GameObject("Shared Sun", typeof(Light)).GetComponent<Light>(); sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(65, -25, 0); sun.intensity = 1.2f; sun.color = new Color(1, .96f, .86f);
            sun.shadows = LightShadows.Soft; RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.73f, .81f, .82f);
            RenderSettings.ambientEquatorColor = new Color(.52f, .62f, .56f); RenderSettings.ambientGroundColor = new Color(.32f, .4f, .36f);
            SetLayer(canvas.gameObject, 5);
            match.gameObject.SetActive(false); toolbar.gameObject.SetActive(false); v.ErrorBanner.SetActive(false);
            EditorUtility.SetDirty(shell); EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(EditorBuildSettings.scenes.Where(x => x.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets(); Debug.Log("Motion Tennis split-screen scene created. One shared world, two render surfaces, one UI/audio output.");
        }
        private static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/Court/" + name + ".mat");
        private static void SetLayer(GameObject go, int layer) { go.layer = layer; foreach (Transform child in go.transform) SetLayer(child.gameObject, layer); }
        private static RectTransform Rect(string name, Transform parent) { var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); r.gameObject.layer = 5; return r; }
        private static void Panel(RectTransform rect, Color color) { var image = rect.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; }
        private static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
        private static void Stretch(RectTransform r, float left, float top, float right, float bottom) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top); }
        private static TMP_Text Text(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color color)
        {
            var r = Rect(name, parent); Place(r, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = theme.Font; t.text = value; t.fontSize = size; t.color = color; t.fontStyle = FontStyles.Bold; t.raycastTarget = false; return t;
        }
        private static Button MakeButton(Transform parent, string label, float x, float y, float w, float h)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Button.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); go.name = label; Place(go.GetComponent<RectTransform>(), x, y, w, h);
            var t = go.GetComponentInChildren<TMP_Text>(); t.text = label; t.fontSize = 24; return go.GetComponent<Button>();
        }
    }
}
