using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Editor
{
    public static class StartInterfaceBuilder
    {
        public const string ScenePath = "Assets/MotionTennis/Scenes/MotionTennisStart.unity";
        private const string Root = "Assets/MotionTennis/";
        private const string Prefabs = Root + "Prefabs/UI/FirstUse/";
        private static MotionTennisTheme theme;
        private static Sprite rounded;
        private static GameObject menuButton, wordmark;

        [MenuItem("Motion Tennis/Start Interface/Create First-Use Scene")]
        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Prefabs);
            File.Copy("Design/Court-Previews/team-a-1920x540.png", Root + "UI/Art/StartCourtBackground.png", true);
            AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "UI/Art/StartCourtBackground.png");
            importer.mipmapEnabled = false; importer.maxTextureSize = 2048; importer.textureCompression = TextureImporterCompression.Compressed; importer.SaveAndReimport();
            theme = AssetDatabase.LoadAssetAtPath<MotionTennisTheme>(Root + "UI/Theme/Courtside.asset");
            rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "UI/Art/RoundedPanel.png");
            menuButton = CreateMenuButton(); wordmark = CreateWordmark();
            var root = Rect("Start Interface", null); Stretch(root, 0, 0, 0, 0);
            var background = Rect("Static Court Background", root); Stretch(background, 0, 0, 0, 0);
            var image = background.gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
            image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "UI/Art/StartCourtBackground.png");
            var fitter = background.gameObject.AddComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fitter.aspectRatio = 1920f / 540;
            var shade = Rect("Contrast Overlay", root); Stretch(shade, 0, 0, 0, 0); Fill(shade, new Color(theme.Ink.r, theme.Ink.g, theme.Ink.b, .62f));
            var v = new FirstUseBindings { Panels = new GameObject[6], Defaults = new Selectable[6] };
            var backs = new List<Button>(); var local = new List<Button>();
            for (int i = 0; i < 6; i++)
            {
                var panel = Rect(((FirstUsePanel)i) + " Panel", root); Stretch(panel, 0, 0, 0, 0);
                panel.gameObject.AddComponent<CanvasGroup>(); v.Panels[i] = panel.gameObject;
            }
            BuildHome(v);
            BuildControllers(v, backs, local);
            BuildHelp(v, backs, local);
            BuildSettings(v, backs);
            BuildConnected(v, backs, local);
            BuildQuit(v, backs);
            v.Back = backs.ToArray(); v.LocalPreview = local.ToArray();
            root.gameObject.AddComponent<StartInterface>().ConfigureBindings(v);
            for (int i = 0; i < 6; i++) v.Panels[i].SetActive(i == 0);
            SavePanelPrefabs(v);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefabs + "StartInterface.prefab"); UnityEngine.Object.DestroyImmediate(root.gameObject);
            var scene = EditorSceneManager.OpenScene(SplitScreenBuilder.ScenePath);
            var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>(); var bindings = shell.Bindings;
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            Stretch(instance.GetComponent<RectTransform>(), 0, 0, 0, 0);
            instance.transform.SetSiblingIndex(bindings.ErrorBanner.transform.GetSiblingIndex());
            var preferences = shell.gameObject.AddComponent<MenuPreferences>();
            var menu = instance.GetComponent<StartInterface>(); menu.ConfigureScene(shell, preferences);
            var oldStart = bindings.Screens[0]; bindings.Screens[0] = instance;
            bindings.LocalPreview = menu.Bindings.Play; bindings.ConnectedSession = menu.Bindings.Connected;
            UnityEngine.Object.DestroyImmediate(oldStart);
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            // Essential slot keys and error banners remain outside these optional tips.
            var tips = new List<GameObject>();
            var training = Rect("Optional Training Tip", bindings.Screens[2].transform); Place(training, 1320, 108, 570, 82);
            Fill(training, theme.Ink);
            Label(training, "Training copy", "TRAINING TIP\nWatch the ball. Time your assigned swing.", 16, 8, 538, 68, 23, theme.Paper);
            tips.Add(training.gameObject);
            var lobbyTip = Rect("Optional Lobby Training Tip", bindings.Screens[1].transform); Place(lobbyTip, 470, 600, 700, 80);
            Label(lobbyTip, "Training copy", "TRAINING TIP\nYour avatar moves. You time the swing.", 0, 0, 700, 80, 25, theme.Ink); tips.Add(lobbyTip.gameObject);
            shell.gameObject.AddComponent<TrainingCueVisibility>().Configure(preferences, tips.ToArray());
            SetLayer(instance, 5); SetLayer(training.gameObject, 5); SetLayer(lobbyTip.gameObject, 5);
            EditorUtility.SetDirty(shell); EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets(); Debug.Log("Motion Tennis first-use scene created with reusable menu panels, working preferences and honest connected availability.");
        }

        private static void BuildHome(FirstUseBindings v)
        {
            var home = v.Panels[0].transform;
            var brand = (GameObject)PrefabUtility.InstantiatePrefab(wordmark, home); Place(brand.GetComponent<RectTransform>(), 100, 108, 865, 135);
            Label(home, "Hero", "YOUR NEXT RALLY\nSTARTS HERE.", 100, 319, 880, 200, 72, theme.Paper);
            Label(home, "Promise", "Four players. Two teams.\nAutomatic movement. You time the swing.", 104, 548, 860, 112, 34, theme.Paper);
            var notice = Rect("Preview Disclosure", home); Place(notice, 100, 731, 865, 205); Fill(notice, theme.Ink);
            Label(notice, "Mode", "LOCAL PREVIEW / KEYBOARD", 28, 24, 805, 44, 30, theme.Primary);
            Label(notice, "Disclosure", "A1  [F]    A2  [G]    B1  [K]    B2  [L]\nFixed match states. Swing intents only.\nLive gameplay and hardware are not connected.", 28, 82, 805, 104, 26, theme.Paper);
            var card = Rect("Main Menu Card", home); card.anchorMin = new Vector2(.57f, .09f); card.anchorMax = new Vector2(.94f, .91f); card.offsetMin = card.offsetMax = Vector2.zero; Fill(card, theme.Ink);
            var stack = Rect("Menu Navigation", card); Stretch(stack, 32, 26, 32, 26);
            var layout = stack.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 12; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            StackText(stack, "Menu heading", "TAKE THE COURT", 48, 34, theme.Paper);
            v.Play = StackButton(stack, "Play", 88, true);
            v.Controllers = StackButton(stack, "Controller Setup", 70, false);
            v.Help = StackButton(stack, "How to Play", 70, false);
            v.Settings = StackButton(stack, "Settings", 70, false);
            v.Quit = StackButton(stack, "Quit", 70, false);
            StackText(stack, "Session heading", "LIVE SESSION", 30, 22, theme.Primary);
            v.Connected = StackButton(stack, "Connected Session", 64, false);
            v.HomeConnectionStatus = StackText(stack, "Availability", "Unavailable / no real provider configured", 48, 23, theme.Paper);
            StackText(stack, "Navigation hint", "Arrow keys: navigate   Enter: select\nEscape: back   Pointer: click", 60, 23, theme.Paper);
            v.Defaults[0] = v.Play;
        }
        private static RectTransform Card(FirstUseBindings v, int index, string title, string subtitle)
        {
            var card = Rect(title, v.Panels[index].transform); card.anchorMin = new Vector2(.07f, .075f); card.anchorMax = new Vector2(.93f, .925f); card.offsetMin = card.offsetMax = Vector2.zero; Fill(card, theme.Ink);
            Label(card, "Title", title, 48, 30, 1500, 74, 48, theme.Paper);
            Label(card, "Subtitle", subtitle, 48, 114, 1500, 62, 27, theme.Paper);
            return card;
        }
        private static void BuildControllers(FirstUseBindings v, List<Button> backs, List<Button> local)
        {
            var c = Card(v, 1, "CONTROLLER SETUP", "Local Preview uses four fixed keyboard slots. No pairing or calibration runs here.");
            string[] names = { "A1", "A2", "B1", "B2" }; string[] keys = { "F", "G", "K", "L" };
            for (int i = 0; i < 4; i++)
            {
                var slot = Rect(names[i] + " Keyboard Slot", c); Place(slot, 48 + i % 2 * 790, 224 + i / 2 * 164, 738, 140); Fill(slot, i < 2 ? theme.TeamA : theme.TeamB);
                Label(slot, "Identity", "TEAM " + (i < 2 ? "A" : "B") + "   /   " + names[i], 26, 16, 680, 42, 32, theme.Ink);
                Label(slot, "Binding", "Press " + keys[i] + " to swing   /   Keyboard assigned", 26, 77, 680, 44, 28, theme.Ink);
            }
            Label(c, "Future hardware", "Controller pairing and calibration are coming later.\nThe next screen is a visibly labeled Local Preview lobby.", 48, 596, 1500, 92, 28, theme.Paper);
            var back = Button(c, "Back", 48, 748, 320, 76); backs.Add(back); v.Defaults[1] = back;
            local.Add(Button(c, "Continue to Local Preview", 902, 748, 626, 76, true));
        }
        private static void BuildHelp(FirstUseBindings v, List<Button> backs, List<Button> local)
        {
            var c = Card(v, 2, "HOW TO PLAY", "The match rules below describe the intended game. This copy previews fixed match states.");
            Label(c, "Game rules", "01   Four players, two teams: A1 + A2 against B1 + B2.\n\n02   Avatars run to the ball automatically.\n\n03   Press your assigned swing button at the right moment.\n\n04   Only the server starts a toss.", 48, 212, 940, 380, 30, theme.Paper);
            var later = Rect("Coming Later", c); Place(later, 1038, 212, 490, 370); Fill(later, theme.Paper);
            Label(later, "Future title", "COMING LATER", 26, 22, 440, 46, 30, theme.Ink);
            Label(later, "Future gestures", "Controller-lift toss\n\nOverhead motion serve\n\nMotion-controlled rackets", 26, 92, 440, 250, 28, theme.Ink);
            Label(c, "Current controls", "KEYBOARD PREVIEW     A1 [F]     A2 [G]     B1 [K]     B2 [L]\nButtons record swing intent only. Toss, hits and moving rallies are not playable yet.", 48, 630, 1480, 92, 28, theme.Primary);
            var back = Button(c, "Back", 48, 748, 320, 76); backs.Add(back); v.Defaults[2] = back;
            local.Add(Button(c, "Play Local Preview", 972, 748, 556, 76, true));
        }
        private static void BuildSettings(FirstUseBindings v, List<Button> backs)
        {
            var c = Card(v, 3, "SETTINGS", "Changes apply immediately and are saved on this computer.");
            v.VolumeLabel = Label(c, "Master volume", "Master volume   70%", 48, 211, 800, 48, 32, theme.Paper);
            v.Volume = Slider(c, 48, 282, 1020, 58); v.TestSound = Button(c, "Test sound", 1190, 270, 338, 76);
            v.Fullscreen = Toggle(c, "Fullscreen", 48, 387, 1480, 64);
            v.DisplayNote = Label(c, "Display availability", "Desktop player only", 140, 461, 1360, 66, 25, theme.Paper);
            v.ReducedMotion = Toggle(c, "Reduced motion / instant panel changes", 48, 553, 1480, 64);
            v.TrainingCues = Toggle(c, "Show training tips", 48, 659, 1480, 64);
            var back = Button(c, "Back", 48, 748, 320, 76); backs.Add(back); v.Defaults[3] = v.Volume;
        }
        private static void BuildConnected(FirstUseBindings v, List<Button> backs, List<Button> local)
        {
            var c = Card(v, 4, "CONNECTED SESSION", "A separate mode. It never substitutes mock data for a missing live provider.");
            var state = Rect("Availability Panel", c); Place(state, 48, 230, 1480, 280); Fill(state, theme.Paper);
            v.ConnectionStatus = Label(state, "Availability", "Unavailable / no real provider configured", 32, 28, 1416, 230, 32, theme.Ink);
            v.Connect = Button(c, "Check Connected Session", 48, 554, 680, 80);
            Label(c, "Provider requirement", "Requires a real presentation adapter.\nPairing, tracking and network support are not supplied by this menu.", 776, 551, 752, 106, 26, theme.Paper);
            var back = Button(c, "Back", 48, 748, 320, 76); backs.Add(back); v.Defaults[4] = back;
            local.Add(Button(c, "Use Local Preview", 972, 748, 556, 76, true));
        }
        private static void BuildQuit(FirstUseBindings v, List<Button> backs)
        {
            var c = Card(v, 5, "LEAVE THE COURT?", "Quit Motion Tennis? You can also return to the menu.");
            Label(c, "Quit behavior", "In the Unity Editor, Quit stops Play mode.\nIn the desktop build, Quit closes the application.", 48, 266, 1450, 132, 34, theme.Paper);
            var back = Button(c, "Back", 48, 748, 320, 76); backs.Add(back); v.Defaults[5] = back;
            v.ConfirmQuit = Button(c, "Quit", 1048, 748, 480, 76, true);
        }
        private static GameObject CreateMenuButton()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Button.prefab");
            var go = UnityEngine.Object.Instantiate(source); go.name = "Menu Button";
            var outline = go.GetComponent<Outline>(); outline.effectColor = theme.Primary; outline.effectDistance = new Vector2(4, -4); outline.enabled = false;
            var button = go.GetComponent<Button>(); var colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(.83f, .88f, .83f); colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.58f, .69f, .61f); colors.disabledColor = new Color(.55f, .6f, .58f); button.colors = colors;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + "MenuButton.prefab"); UnityEngine.Object.DestroyImmediate(go); return prefab;
        }
        private static GameObject CreateWordmark()
        {
            var r = Rect("Motion Tennis Wordmark", null); r.sizeDelta = new Vector2(865, 135);
            var icon = Rect("Court Symbol", r); Place(icon, 0, 10, 104, 112); Fill(icon, theme.Primary);
            var inset = Rect("Court Ink", icon); Place(inset, 7, 7, 90, 98); Fill(inset, theme.Ink);
            Line(inset, "Net", 0, 48, 90, 5); Line(inset, "Center service", 43, 19, 4, 60); Line(inset, "Near service", 0, 77, 90, 4); Line(inset, "Far service", 0, 19, 90, 4);
            Label(r, "Wordmark", "MOTION\nTENNIS", 138, 0, 705, 135, 54, theme.Paper);
            var prefab = PrefabUtility.SaveAsPrefabAsset(r.gameObject, Prefabs + "Wordmark.prefab"); UnityEngine.Object.DestroyImmediate(r.gameObject); return prefab;
        }
        private static void Line(Transform p, string name, float x, float y, float w, float h) { var r = Rect(name, p); Place(r, x, y, w, h); Fill(r, theme.Primary); }
        private static void SavePanelPrefabs(FirstUseBindings v)
        {
            // Standalone panels contain reusable graphics/controls; StartInterface supplies navigation.
            for (int i = 1; i < v.Panels.Length; i++) PrefabUtility.SaveAsPrefabAsset(v.Panels[i], Prefabs + ((FirstUsePanel)i) + "Panel.prefab");
        }
        private static Button StackButton(Transform parent, string label, float height, bool primary)
        { var b = Button(parent, label, 0, 0, 400, height, primary); b.gameObject.AddComponent<LayoutElement>().preferredHeight = height; return b; }
        private static TMP_Text StackText(Transform p, string name, string text, float height, float size, Color color)
        { var t = Label(p, name, text, 0, 0, 600, height, size, color); t.gameObject.AddComponent<LayoutElement>().preferredHeight = height; return t; }
        private static Button Button(Transform p, string text, float x, float y, float w, float h, bool primary = false)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(menuButton, p); go.name = text; Place(go.GetComponent<RectTransform>(), x, y, w, h);
            go.GetComponent<Image>().color = primary ? theme.Primary : theme.Paper;
            var label = go.GetComponentInChildren<TMP_Text>(); label.text = text; label.fontSize = 30; label.color = theme.Ink;
            return go.GetComponent<Button>();
        }
        private static Toggle Toggle(Transform parent, string text, float x, float y, float w, float h)
        {
            var r = Rect(text, parent); Place(r, x, y, w, h); var t = r.gameObject.AddComponent<Toggle>();
            var box = Rect("Checkbox", r); Place(box, 0, 0, 64, 64); Fill(box, theme.Paper); box.GetComponent<Image>().raycastTarget = true;
            var outline = box.gameObject.AddComponent<Outline>(); outline.effectColor = theme.Primary; outline.effectDistance = new Vector2(4, -4); outline.enabled = false;
            r.gameObject.AddComponent<SelectableFocusRing>().Configure(outline);
            var check = Rect("Checked", box); Place(check, 12, 12, 40, 40);
            var mark = Label(check, "Check text", "X", 3, -1, 36, 42, 32, theme.Ink); mark.alignment = TextAlignmentOptions.Center;
            t.targetGraphic = box.GetComponent<Image>(); t.graphic = mark; t.isOn = false;
            var label = Label(r, "Label", text, 92, 10, w - 92, 48, 31, theme.Paper);
            label.raycastTarget = true; return t;
        }
        private static Slider Slider(Transform parent, float x, float y, float w, float h)
        {
            var r = Rect("Volume Slider", parent); Place(r, x, y, w, h); var s = r.gameObject.AddComponent<Slider>();
            var track = Rect("Track", r); Place(track, 0, 18, w, 22); Fill(track, theme.Paper); track.GetComponent<Image>().raycastTarget = true;
            var fillArea = Rect("Fill Area", r); Stretch(fillArea, 16, 18, 16, 18);
            var fill = Rect("Fill", fillArea); Stretch(fill, 0, 0, 0, 0); Fill(fill, theme.TeamA); s.fillRect = fill;
            var handleArea = Rect("Handle Area", r); Stretch(handleArea, 16, 0, 16, 0);
            var handle = Rect("Handle", handleArea); handle.sizeDelta = new Vector2(32, 0); Fill(handle, theme.Primary); handle.GetComponent<Image>().raycastTarget = true;
            var outline = handle.gameObject.AddComponent<Outline>(); outline.effectColor = theme.Paper; outline.effectDistance = new Vector2(4, -4); outline.enabled = false;
            r.gameObject.AddComponent<SelectableFocusRing>().Configure(outline);
            s.handleRect = handle; s.targetGraphic = handle.GetComponent<Image>(); s.minValue = 0; s.maxValue = 1; s.value = .7f; return s;
        }
        private static TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color color)
        {
            var r = Rect(name, parent); Place(r, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = theme.Font; t.text = value; t.fontSize = size; t.color = color; t.fontStyle = FontStyles.Bold; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal; return t;
        }
        private static RectTransform Rect(string name, Transform parent) { var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); if (parent != null) r.SetParent(parent, false); r.gameObject.layer = 5; return r; }
        private static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
        private static void Stretch(RectTransform r, float l, float t, float right, float b) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-right, -t); }
        private static void Fill(RectTransform r, Color color) { var image = r.gameObject.AddComponent<Image>(); image.sprite = rounded; image.type = Image.Type.Sliced; image.color = color; image.raycastTarget = false; }
        private static void SetLayer(GameObject go, int layer) { go.layer = layer; foreach (Transform child in go.transform) SetLayer(child.gameObject, layer); }
    }
}
