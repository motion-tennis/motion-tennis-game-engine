using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Editor
{
    public static class PresentationFoundationBuilder
    {
        public const string Root = "Assets/MotionTennis";
        public const string ScenePath = Root + "/Scenes/MotionTennisPreview.unity";
        private static MotionTennisTheme theme;
        private static Sprite rounded;
        private static GameObject buttonPrefab;
        private static GameObject panelPrefab;
        private static GameObject badgePrefab;
        private static GameObject slotPrefab;

        [MenuItem("Motion Tennis/Create Presentation Foundation")]
        public static void Build()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log("Motion Tennis foundation already exists. Open its scene to preview it; existing assets were preserved.");
                return;
            }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in new[] { "Scenes", "Prefabs/UI", "Scripts", "UI/Theme", "UI/Input", "UI/Art", "Art", "Materials", "Prototype" })
                Directory.CreateDirectory(Root + "/" + path);
            AssetDatabase.Refresh();
            theme = AssetDatabase.LoadAssetAtPath<MotionTennisTheme>(Root + "/UI/Theme/Courtside.asset");
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<MotionTennisTheme>();
                theme.Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Root + "/UI/TextMeshPro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                if (theme.Font == null) throw new InvalidOperationException("The bundled TMP Essential Resources font must be prepared before building the foundation.");
                AssetDatabase.CreateAsset(theme, Root + "/UI/Theme/Courtside.asset");
            }
            rounded = CreateRoundedSprite();
            panelPrefab = CreatePanelPrefab();
            buttonPrefab = CreateButtonPrefab();
            badgePrefab = CreateBadgePrefab();
            slotPrefab = CreateSlotPrefab();
            var actions = CreateInputActions();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrap = new GameObject("Motion Tennis Bootstrap");
            var mock = bootstrap.AddComponent<MockMatchProvider>();
            var router = bootstrap.AddComponent<PresentationInputRouter>();
            var shell = bootstrap.AddComponent<PresentationShell>();
            var eventObject = new GameObject("Motion Tennis EventSystem");
            var eventSystem = eventObject.AddComponent<EventSystem>();
            var inputModule = eventObject.AddComponent<InputSystemUIInputModule>();
            inputModule.UnassignActions();
            var canvasObject = new GameObject("Motion Tennis Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = theme.ReferenceResolution;
            scaler.matchWidthOrHeight = .5f;
            var background = canvasObject.AddComponent<Image>();
            background.color = theme.Paper;
            background.raycastTarget = false;
            var view = new ShellBindings { Screens = new GameObject[4], PlayerSlots = new PlayerSlotView[4], FixtureButtons = new Button[5], InputModule = inputModule, EventSystem = eventSystem };
            var safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
            Stretch(safe, canvasObject.transform, 48, 36, 48, 36);
            Label(safe, "Wordmark", "MOTION TENNIS", 0, 0, 730, 65, 38, theme.Ink, FontStyles.Bold);
            var mode = Spawn(badgePrefab, safe, "Session Mode", 1150, 0, 674, 64);
            view.Mode = mode.GetComponentInChildren<TMP_Text>();
            view.ProviderStatus = Label(safe, "Provider Status", "Local Preview / MockMatchProvider", 0, 78, 1824, 48, 24, theme.MutedInk);
            var error = Spawn(panelPrefab, safe, "Technical Error Banner", 0, 129, 1824, 60);
            error.GetComponent<Image>().color = theme.Error;
            view.ErrorBanner = error;
            view.Error = Label(error.transform, "Error", "Provider unavailable", 20, 9, 1784, 45, 24, theme.Surface, FontStyles.Bold);
            error.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                var screen = new GameObject(((ShellScreen)i) + " Screen", typeof(RectTransform));
                Stretch(screen.GetComponent<RectTransform>(), safe, 0, 208, 0, 80);
                view.Screens[i] = screen;
            }
            BuildStart(view);
            BuildLobby(view);
            BuildMatch(view);
            BuildResults(view);
            view.FixtureToolbar = new GameObject("Local Preview Fixture Toolbar", typeof(RectTransform));
            Place(view.FixtureToolbar.GetComponent<RectTransform>(), safe, 0, 888, 1824, 78);
            Label(view.FixtureToolbar.transform, "Fixture Label", "MOCK FIXTURES", 0, 15, 330, 52, 24, theme.MutedInk, FontStyles.Bold);
            var fixtureNames = new[] { "Ready", "Rally", "Paused", "End change", "Finished" };
            for (int i = 0; i < 5; i++) view.FixtureButtons[i] = Button(view.FixtureToolbar.transform, fixtureNames[i], 350 + 292 * i, 0, 276, 72, false);
            view.InputHint = Label(safe, "Input Context", "UI focus active / swing actions disabled", 0, 977, 1824, 38, 22, theme.MutedInk);
            shell.Configure(theme, actions, mock, router, view);
            view.Screens[0].SetActive(true);
            for (int i = 1; i < 4; i++) view.Screens[i].SetActive(false);
            view.FixtureToolbar.SetActive(false);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Motion Tennis foundation created: " + ScenePath);
        }

        private static void BuildStart(ShellBindings view)
        {
            var parent = view.Screens[0].transform;
            var backdrop = parent.gameObject.AddComponent<Image>();
            backdrop.sprite = rounded; backdrop.type = Image.Type.Sliced; backdrop.color = theme.Ink;
            Label(parent, "Title", "PLAY THE\nNEXT RALLY.", 56, 42, 870, 240, 92, theme.Paper, FontStyles.Bold);
            Label(parent, "Introduction", "Four players. Two teams.\nAutomatic movement. You time the swing.", 60, 296, 950, 104, 30, theme.Paper);
            view.LocalPreview = Button(parent, "Play / Local Preview", 60, 451, 790, 76, true);
            view.ConnectedSession = Button(parent, "Connected Session", 60, 552, 790, 76, false);
            var panel = Spawn(panelPrefab, parent, "Preview Overview", 1035, 42, 730, 586);
            Label(panel.transform, "Overview Title", "ONE COURT.\nFOUR PLAYERS.", 42, 33, 650, 170, 54, theme.Ink, FontStyles.Bold);
            Label(panel.transform, "Teams", "TEAM A     A1 + A2\n\nTEAM B     B1 + B2", 42, 244, 650, 180, 36, theme.Ink, FontStyles.Bold);
            Label(panel.transform, "Preview Disclosure", "Preview shell / fixed example states\nNo hardware connection or ball simulation", 42, 456, 650, 88, 24, theme.MutedInk);
        }

        private static void BuildLobby(ShellBindings view)
        {
            var parent = view.Screens[1].transform;
            Label(parent, "Title", "Your team. Your timing.", 0, 0, 1824, 70, 48, theme.Ink, FontStyles.Bold);
            Label(parent, "Description", "Four assigned keyboard slots / readiness is mocked in this foundation.", 0, 78, 1824, 48, 26, theme.MutedInk);
            Label(parent, "Team A", "TEAM A", 0, 145, 850, 50, 32, theme.Ink, FontStyles.Bold);
            Label(parent, "Team B", "TEAM B", 950, 145, 850, 50, 32, theme.Ink, FontStyles.Bold);
            var mockFrame = MockMatchProvider.CreateFixture(MockFixture.Ready);
            for (int i = 0; i < 4; i++)
            {
                var instance = Spawn(slotPrefab, parent, ((PlayerSlot)(i + 1)).ToString(), i < 2 ? 0 : 950, 210 + i % 2 * 192, 874, 168);
                view.PlayerSlots[i] = instance.GetComponent<PlayerSlotView>();
                view.PlayerSlots[i].Bind(mockFrame.Snapshot.Configuration.Players[i], theme, true);
            }
            view.LobbyBack = Button(parent, "Back", 0, 602, 360, 72, false);
            view.OpenMatch = Button(parent, "Open Match Preview", 1234, 602, 590, 72, true);
        }

        private static void BuildMatch(ShellBindings view)
        {
            var parent = view.Screens[2].transform;
            view.Score = Label(parent, "Shared Score", "TEAM A    0 : 0    TEAM B\nGames 0:0    Sets 0:0", 330, 0, 1170, 112, 36, theme.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            view.MatchBack = Button(parent, "Lobby / Escape", 1454, 4, 370, 72, false);
            view.SnapshotIdentity = Label(parent, "Snapshot", "Ready / version 1", 0, 119, 1824, 72, 24, theme.MutedInk);
            var labelA = TeamPanel(parent, "Team A View", Team.A, 210);
            var labelB = TeamPanel(parent, "Team B View", Team.B, 422);
            view.TeamA = Camera(Team.A, labelA, new Rect(0, .5f, 1, .5f));
            view.TeamB = Camera(Team.B, labelB, new Rect(0, 0, 1, .5f));
            view.Event = Label(parent, "Ordered Events", "No new visual events", 0, 620, 1824, 56, 22, theme.MutedInk);
        }

        private static TMP_Text TeamPanel(Transform parent, string name, Team team, float y)
        {
            var panel = Spawn(panelPrefab, parent, name, 0, y, 1824, 190);
            var stripe = new GameObject("Team Stripe", typeof(RectTransform), typeof(Image));
            Place(stripe.GetComponent<RectTransform>(), panel.transform, 0, 0, 12, 190);
            stripe.GetComponent<Image>().color = team == Team.A ? theme.TeamA : theme.TeamB;
            Label(panel.transform, "Team Label", "TEAM " + team, 34, 25, 390, 64, 36, theme.Ink, FontStyles.Bold);
            return Label(panel.transform, "Consumer Snapshot", "No snapshot", 450, 16, 1330, 160, 27, theme.Ink);
        }

        private static TeamSnapshotConsumer Camera(Team team, TMP_Text summary, Rect viewport)
        {
            var go = new GameObject("Team " + team + " Camera / Snapshot Consumer");
            var camera = go.AddComponent<UnityEngine.Camera>();
            // Render the shell once. The second camera is a data consumer until step 04.
            camera.rect = new Rect(0, 0, 1, 1); camera.enabled = team == Team.A;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = theme.Paper; camera.cullingMask = 0;
            if (team == Team.A) { go.tag = "MainCamera"; go.AddComponent<AudioListener>(); }
            var consumer = go.AddComponent<TeamSnapshotConsumer>();
            consumer.Configure(team, summary);
            return consumer;
        }

        private static void BuildResults(ShellBindings view)
        {
            var parent = view.Screens[3].transform;
            Label(parent, "Title", "MATCH RESULT / FIXTURE", 0, 30, 1824, 70, 42, theme.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            view.Results = Label(parent, "Result", "No completed-match result in this fixture", 200, 150, 1424, 300, 54, theme.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            view.ResultsBack = Button(parent, "Return to Lobby", 612, 526, 600, 80, true);
        }

        private static GameObject CreatePanelPrefab()
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var image = go.GetComponent<Image>(); image.sprite = rounded; image.type = Image.Type.Sliced; image.color = theme.Surface;
            return SavePrefab(go, "Panel");
        }

        private static GameObject CreateButtonPrefab()
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(ButtonFocusRing));
            var image = go.GetComponent<Image>(); image.sprite = rounded; image.type = Image.Type.Sliced; image.color = theme.Primary;
            var button = go.GetComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.highlightedColor = new Color(.9f, .94f, .88f); colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.75f, .82f, .7f); colors.disabledColor = new Color(.65f, .68f, .65f); button.colors = colors;
            var outline = go.GetComponent<Outline>(); outline.effectColor = theme.Ink; outline.effectDistance = new Vector2(3, -3); outline.enabled = false;
            var text = Label(go.transform, "Label", "Button", 12, 6, 356, 60, 30, theme.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, go.transform, 12, 6, 12, 6);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(380, 72);
            return SavePrefab(go, "Button");
        }

        private static GameObject CreateBadgePrefab()
        {
            var go = UnityEngine.Object.Instantiate(panelPrefab); go.name = "Status Badge";
            go.GetComponent<Image>().color = theme.Primary;
            var text = Label(go.transform, "Label", "LOCAL PREVIEW / MOCK DATA", 15, 8, 620, 48, 24, theme.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, go.transform, 15, 8, 15, 8);
            return SavePrefab(go, "StatusBadge");
        }

        private static GameObject CreateSlotPrefab()
        {
            var go = UnityEngine.Object.Instantiate(panelPrefab); go.name = "Player Slot";
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(874, 168);
            var stripe = new GameObject("Team Stripe", typeof(RectTransform), typeof(Image));
            Place(stripe.GetComponent<RectTransform>(), go.transform, 0, 0, 12, 168);
            var identity = Label(go.transform, "Identity", "A1", 36, 20, 760, 49, 36, theme.Ink, FontStyles.Bold);
            var binding = Label(go.transform, "Binding", "Keyboard F / Right hand", 36, 75, 790, 40, 26, theme.MutedInk);
            var readiness = Label(go.transform, "Readiness", "Ready (mock)", 36, 120, 790, 38, 24, theme.Ready);
            go.AddComponent<PlayerSlotView>().Configure(identity, binding, readiness, stripe.GetComponent<Image>());
            return SavePrefab(go, "PlayerSlot");
        }

        private static GameObject SavePrefab(GameObject go, string name)
        {
            var path = Root + "/Prefabs/UI/" + name + ".prefab";
            var result = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return result;
        }

        private static GameObject Spawn(GameObject prefab, Transform parent, string name, float x, float y, float w, float h)
        {
            var result = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            result.name = name;
            Place(result.GetComponent<RectTransform>(), parent, x, y, w, h);
            return result;
        }

        private static Button Button(Transform parent, string label, float x, float y, float w, float h, bool primary)
        {
            var go = Spawn(buttonPrefab, parent, label, x, y, w, h);
            go.GetComponent<Image>().color = primary ? theme.Primary : theme.Surface;
            go.GetComponentInChildren<TMP_Text>().text = label;
            return go.GetComponent<Button>();
        }

        private static TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h,
            float size, Color color, FontStyles style = FontStyles.Normal, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Place(go.GetComponent<RectTransform>(), parent, x, y, w, h);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = theme.Font; label.text = value; label.fontSize = size; label.color = color;
            label.fontStyle = style; label.alignment = alignment; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        private static void Place(RectTransform rect, Transform parent, float x, float y, float w, float h)
        {
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rect, Transform parent, float left, float top, float right, float bottom)
        {
            rect.SetParent(parent, false); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }

        private static Sprite CreateRoundedSprite()
        {
            var path = Root + "/UI/Art/RoundedPanel.png";
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float dx = Mathf.Max(16 - x, x - 47, 0), dy = Mathf.Max(16 - y, y - 47, 0);
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(16.5f - Mathf.Sqrt(dx * dx + dy * dy))));
            }
            texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.textureType = TextureImporterType.Sprite;
            importer.spriteBorder = new Vector4(17, 17, 17, 17); importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static InputActionAsset CreateInputActions()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            var ui = asset.AddActionMap("UI");
            var navigate = ui.AddAction("Navigate", InputActionType.PassThrough, expectedControlLayout: "Vector2");
            navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            navigate.AddBinding("<Gamepad>/dpad");
            var submit = ui.AddAction("Submit", InputActionType.Button); submit.AddBinding("<Keyboard>/enter"); submit.AddBinding("<Gamepad>/buttonSouth");
            var cancel = ui.AddAction("Cancel", InputActionType.Button); cancel.AddBinding("<Keyboard>/escape"); cancel.AddBinding("<Gamepad>/buttonEast");
            ui.AddAction("Point", InputActionType.PassThrough, "<Mouse>/position", expectedControlLayout: "Vector2");
            ui.AddAction("Click", InputActionType.PassThrough, "<Mouse>/leftButton", expectedControlLayout: "Button");
            ui.AddAction("ScrollWheel", InputActionType.PassThrough, "<Mouse>/scroll", expectedControlLayout: "Vector2");
            var gameplay = asset.AddActionMap("Gameplay");
            var keys = new[] { "f", "g", "k", "l" };
            for (int i = 0; i < 4; i++) gameplay.AddAction("Swing" + (PlayerSlot)(i + 1), InputActionType.Button, "<Keyboard>/" + keys[i]);
            gameplay.FindAction("SwingA1").AddBinding("<Gamepad>/buttonSouth");
            var back = gameplay.AddAction("Back", InputActionType.Button, "<Keyboard>/escape"); back.AddBinding("<Gamepad>/start");
            var path = Root + "/UI/Input/MotionTennis.inputactions";
            File.WriteAllText(path, asset.ToJson()); UnityEngine.Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        }
    }
}
