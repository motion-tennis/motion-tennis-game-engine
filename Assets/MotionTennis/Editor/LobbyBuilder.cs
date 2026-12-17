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
    public static class LobbyBuilder
    {
        public const string ScenePath = "Assets/MotionTennis/Scenes/MotionTennisLobby.unity";
        private const string Root = "Assets/MotionTennis/";
        private const string Prefabs = Root + "Prefabs/UI/Lobby/";
        private static MotionTennisTheme theme;
        private static Sprite rounded;
        private static GameObject buttonPrefab;
        [MenuItem("Motion Tennis/Lobby/Create Four-Player Lobby")]
        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Prefabs); AssetDatabase.Refresh();
            theme = AssetDatabase.LoadAssetAtPath<MotionTennisTheme>(Root + "UI/Theme/Courtside.asset");
            rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "UI/Art/RoundedPanel.png");
            buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Button.prefab");
            var root = Rect("Four-Player Lobby", null); Stretch(root); Fill(root, theme.Paper);
            var body = Rect("Lobby Body", root); Stretch(body); var group = body.gameObject.AddComponent<CanvasGroup>();
            var v = new LobbyViewBindings { Cards = new LobbySlotCard[4], Body = group };
            Text(body, "Title", "YOUR TEAM. YOUR TIMING.", 48, 26, 1040, 65, 42, theme.Ink);
            v.Mode = Text(body, "Session Mode", "LOCAL PREVIEW", 48, 100, 1150, 40, 25, theme.Ink);
            v.UseLocal = Button(body, "Local Preview", 1260, 28, 290, 62);
            v.UseConnected = Button(body, "Connected Session", 1566, 28, 306, 62);
            v.Notice = Text(body, "Setup Notice", "Select a slot. Add four keyboard players, or open Mock Setup.", 48, 148, 1824, 56, 24, theme.MutedInk);
            for (int team = 0; team < 2; team++)
            {
                float x = team == 0 ? 48 : 982;
                var panel = Rect("Team " + (team == 0 ? "A" : "B") + " Panel", body); Place(panel, x, 222, 890, 658);
                var stripe = Rect("Team Stripe", panel); Place(stripe, 0, 0, 12, 44); Fill(stripe, team == 0 ? theme.TeamA : theme.TeamB);
                Text(panel, "Team Label", team == 0 ? "TEAM A  /  A1 + A2" : "TEAM B  /  B1 + B2", 28, 0, 850, 44, 32, theme.Ink);
                for (int member = 0; member < 2; member++)
                {
                    int i = team * 2 + member;
                    var card = BuildCard((PlayerSlot)(i + 1));
                    var prefab = PrefabUtility.SaveAsPrefabAsset(card.gameObject, Prefabs + ((PlayerSlot)(i + 1)) + "PlayerCard.prefab");
                    UnityEngine.Object.DestroyImmediate(card.gameObject);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, panel); Place(instance.GetComponent<RectTransform>(), 0, 58 + member * 308, 890, 292);
                    v.Cards[i] = instance.GetComponent<LobbySlotCard>();
                }
            }
            v.SelectedSlot = Text(body, "Explicit Slot Selection", "Selected: A1 / Team A", 48, 905, 340, 60, 27, theme.Ink);
            v.AddKeyboard = Button(body, "Add Keyboard Player", 410, 902, 400, 64, true);
            v.SetupLab = Button(body, "Setup / Mock Lab", 830, 902, 370, 64);
            v.Reassign = Button(body, "Reassign", 1220, 902, 300, 64);
            v.Pause = Button(body, "Pause Preview", 1540, 902, 332, 64);
            v.Back = Button(body, "Back", 48, 996, 270, 64);
            v.StartCondition = Text(body, "First Unmet Start Condition", "A1: add a player.", 354, 994, 1010, 72, 25, theme.Ink);
            v.Start = Button(body, "Start Match", 1402, 996, 470, 64, true);
            BuildDialog(root, v);
            root.gameObject.AddComponent<LobbyPresenter>().Configure(v, theme);
            v.Dialog.SetActive(false);
            var asset = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefabs + "FourPlayerLobby.prefab"); UnityEngine.Object.DestroyImmediate(root.gameObject);
            var scene = EditorSceneManager.OpenScene(StartInterfaceBuilder.ScenePath);
            var shell = UnityEngine.Object.FindFirstObjectByType<PresentationShell>(); var bindings = shell.Bindings;
            var startMenu = UnityEngine.Object.FindFirstObjectByType<StartInterface>(FindObjectsInactive.Include);
            foreach (var text in startMenu.Bindings.Panels[1].GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.text.Contains("Keyboard assigned")) text.text = text.text.Replace("Keyboard assigned", "Add player in lobby");
                if (text.name == "Subtitle") text.text = "Local Preview uses fixed F/G/K/L bindings. Add keyboard players in the lobby.";
                PrefabUtility.RecordPrefabInstancePropertyModifications(text);
            }
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            var lobbyObject = (GameObject)PrefabUtility.InstantiatePrefab(asset, canvas.transform); Stretch(lobbyObject.GetComponent<RectTransform>());
            lobbyObject.transform.SetSiblingIndex(bindings.ErrorBanner.transform.GetSiblingIndex());
            var local = shell.gameObject.AddComponent<MockLobbyAdapter>();
            var coordinator = shell.gameObject.AddComponent<LobbyCoordinator>(); coordinator.Configure(shell, local); shell.ConfigureLobby(coordinator);
            var presenter = lobbyObject.GetComponent<LobbyPresenter>(); presenter.ConfigureCoordinator(coordinator);
            PrefabUtility.RecordPrefabInstancePropertyModifications(presenter);
            var old = bindings.Screens[1]; bindings.Screens[1] = lobbyObject;
            bindings.LobbyBack = presenter.Bindings.Back; bindings.OpenMatch = presenter.Bindings.Start;
            bindings.PlayerSlots = Array.Empty<PlayerSlotView>(); UnityEngine.Object.DestroyImmediate(old);
            SetLayer(lobbyObject, 5); lobbyObject.SetActive(false);
            EditorUtility.SetDirty(shell); EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets(); Debug.Log("Motion Tennis lobby created: four stable slots, explicit preview assignment, Mock barriers and a replaceable connected status/control adapter.");
        }
        private static LobbySlotCard BuildCard(PlayerSlot slot)
        {
            var r = Rect(slot + " Player Card", null); r.sizeDelta = new Vector2(890, 292); Fill(r, theme.Surface);
            var view = r.gameObject.AddComponent<LobbySlotCard>(); view.Slot = slot;
            var selected = Rect("Selected Slot Marker", r); Place(selected, 0, 0, 8, 292); Fill(selected, theme.Ink); view.SelectedBorder = selected.GetComponent<Image>();
            var avatar = Rect("Editable Avatar Preview", r); Place(avatar, 22, 35, 100, 150);
            var head = Rect("Head", avatar); Place(head, 33, 0, 42, 44); Fill(head, MotionTennisTheme.Hex("C99173"));
            var torso = Rect("Jersey", avatar); Place(torso, 22, 48, 64, 67); Fill(torso, (int)slot <= 2 ? theme.TeamA : theme.TeamB);
            var legs = Rect("Legs", avatar); Place(legs, 30, 116, 46, 28); Fill(legs, theme.Ink);
            var racket = Rect("Selected Hand Racket", avatar); Place(racket, 82, 57, 20, 68); Fill(racket, theme.Border); view.RacketPreview = racket;
            Text(torso, "Avatar Identity", slot.ToString(), 8, 17, 48, 32, 22, theme.Ink);
            Text(r, "Avatar Label", "PREVIEW", 20, 198, 106, 26, 18, theme.MutedInk);
            view.SlotLabel = Text(r, "Slot", slot.ToString(), 142, 15, 82, 46, 34, theme.Ink);
            view.PlayerName = Text(r, "Player Name", "Player name: Waiting for player", 240, 20, 620, 42, 28, theme.Ink);
            view.HandInput = Text(r, "Hand and Input", "Right hand / No input assigned", 142, 76, 718, 38, 25, theme.Ink);
            view.Connection = Text(r, "Connection", "Connection: Waiting for player", 142, 116, 718, 34, 24, theme.MutedInk);
            view.Calibration = Text(r, "Calibration", "Calibration: Not started", 142, 153, 718, 34, 24, theme.MutedInk);
            view.Readiness = Text(r, "Readiness", "Not ready", 142, 190, 718, 34, 24, theme.MutedInk);
            view.Select = Button(r, "Select " + slot, 20, 236, 184, 48);
            view.ChangeHand = Button(r, "Change Hand", 220, 236, 250, 48);
            view.Retry = Button(r, "Retry", 486, 236, 166, 48);
            view.Details = Button(r, "Details", 668, 236, 200, 48);
            return view;
        }
        private static void BuildDialog(RectTransform root, LobbyViewBindings v)
        {
            var modal = Rect("Setup Modal", root); Stretch(modal); Fill(modal, new Color(.03f, .07f, .09f, .88f)); modal.GetComponent<Image>().raycastTarget = true; v.Dialog = modal.gameObject;
            var card = Rect("Modal Card", modal); Place(card, 96, 60, 1728, 960); Fill(card, theme.Ink);
            v.DialogTitle = Text(card, "Dialog Title", "BINDING DETAILS", 48, 30, 1632, 64, 42, theme.Paper);
            Text(card, "Mode Disclosure", "Explicit selection and confirmation. Mock controls never establish real hardware readiness.", 48, 104, 1632, 42, 25, theme.Primary);
            var details = Rect("Binding Details", card); Stretch(details); v.DetailsContent = details.gameObject;
            v.DetailText = Text(details, "Advanced Identity and Barrier Status", "No binding", 48, 178, 1632, 510, 27, theme.Paper);
            v.Confirm = Button(details, "Confirm Binding", 48, 727, 560, 70, true);
            v.Reject = Button(details, "Reject Binding", 644, 727, 560, 70);
            var lab = Rect("Mock Setup Lab", card); Stretch(lab); v.LabContent = lab.gameObject;
            v.LabText = Text(lab, "Workflow and Selected Candidate", "No candidates", 48, 171, 1632, 240, 26, theme.Paper);
            v.Discover = Button(lab, "Discover Controllers", 48, 438, 370, 66);
            v.NextCandidate = Button(lab, "Next Candidate", 438, 438, 370, 66);
            v.Reserve = Button(lab, "Reserve for Selected Slot", 828, 438, 460, 66, true);
            v.Advance = Button(lab, "Mock Next Step", 1308, 438, 372, 66);
            var fixtures = Rect("Explicitly Mock Fixtures", lab); Place(fixtures, 48, 548, 1632, 240); v.FixtureControls = fixtures.gameObject;
            Text(fixtures, "Fixture Disclosure", "MOCK SCENARIOS / replaces the local setup fixture. No hardware is used.", 0, 0, 1632, 40, 25, theme.Primary);
            string[] names = { "Mock: Four Ready", "Mock: Three Ready", "Mock: Duplicate", "Mock: Rejected", "Mock: Disconnect", "Mock: Reconnect", "Mock: Workflow" };
            v.Fixtures = new Button[7];
            for (int i = 0; i < names.Length; i++) v.Fixtures[i] = Button(fixtures, names[i], i % 4 * 410, 64 + i / 4 * 90, 390, 66);
            var reassignment = Rect("Explicit Reassignment", card); Stretch(reassignment); v.ReassignContent = reassignment.gameObject;
            v.TargetText = Text(reassignment, "Source and Destination", "Select destination", 48, 190, 1632, 330, 30, theme.Paper);
            v.NextTarget = Button(reassignment, "Next Destination", 48, 600, 560, 76);
            v.ConfirmReassign = Button(reassignment, "Confirm Reassignment", 644, 600, 670, 76, true);
            v.DialogBack = Button(card, "Back", 48, 850, 320, 70);
            v.DialogError = Text(card, "Command Result", "", 410, 850, 1270, 76, 25, theme.Primary);
            foreach (var outline in card.GetComponentsInChildren<Outline>(true)) outline.effectColor = theme.Primary;
        }
        private static Button Button(Transform parent, string text, float x, float y, float w, float h, bool primary = false)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, parent); go.name = text;
            Place(go.GetComponent<RectTransform>(), x, y, w, h); go.GetComponent<Image>().color = primary ? theme.Primary : theme.Paper;
            var label = go.GetComponentInChildren<TMP_Text>(); label.text = text; label.fontSize = h <= 50 ? 23 : 26; label.color = theme.Ink; label.richText = false;
            return go.GetComponent<Button>();
        }
        private static TMP_Text Text(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color)
        {
            var r = Rect(name, parent); Place(r, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = theme.Font; t.text = text; t.fontSize = size; t.color = color; t.fontStyle = FontStyles.Bold; t.raycastTarget = false; t.richText = false;
            t.textWrappingMode = TextWrappingModes.Normal; return t;
        }
        private static RectTransform Rect(string name, Transform parent)
        { var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); if (parent != null) r.SetParent(parent, false); r.gameObject.layer = 5; return r; }
        private static void Place(RectTransform r, float x, float y, float w, float h)
        { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Fill(RectTransform r, Color color) { var i = r.gameObject.AddComponent<Image>(); i.sprite = rounded; i.type = Image.Type.Sliced; i.color = color; i.raycastTarget = false; }
        private static void SetLayer(GameObject go, int layer) { go.layer = layer; foreach (Transform child in go.transform) SetLayer(child.gameObject, layer); }
    }
}
