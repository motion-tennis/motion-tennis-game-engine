using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace MotionTennis.Presentation.Editor
{
    public static class PlayerReviewBuilder
    {
        public const string ScenePath = "Assets/MotionTennis/Scenes/MotionTennisCharacters.unity";
        [MenuItem("Motion Tennis/Players/Create Character Review Scene and Prefabs")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var source = new GameObject[4]; var racket = Resources.Load<GameObject>("MotionTennis/Players/SeparateRacket");
            for (int i = 0; i < 4; i++)
            {
                source[i] = Resources.Load<GameObject>("MotionTennis/Players/" + (PlayerSlot)(i + 1));
                if (source[i] == null || source[i].GetComponent<TennisPlayerVisual>() == null)
                    throw new InvalidOperationException("Reimport the character family before creating its review scene.");
            }
            var courtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MotionTennis/Prefabs/Court/Court.prefab");
            if (courtPrefab == null) throw new InvalidOperationException("The existing Court prefab is required.");
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); Debug.Log("Existing character review scene preserved."); return; }
            Directory.CreateDirectory("Assets/MotionTennis/Prefabs/Players");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var court = (GameObject)PrefabUtility.InstantiatePrefab(courtPrefab, scene);
            var anchors = court.GetComponent<CourtAnchors>();
            if (anchors == null) anchors = court.GetComponentInChildren<CourtAnchors>();
            var roots = new Transform[4]; var players = new TennisPlayerVisual[4];
            for (int i = 0; i < 4; i++)
            {
                var root = new GameObject(((PlayerSlot)(i + 1)) + " AvatarRoot"); roots[i] = root.transform;
                var visualRoot = new GameObject("Visual / independent from movement root").transform;
                visualRoot.SetParent(root.transform, false); visualRoot.localRotation = Quaternion.Euler(0, 180, 0);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source[i], visualRoot);
                var player = instance.GetComponent<TennisPlayerVisual>(); players[i] = player;
                instance.transform.localRotation = player.FacingCorrection;
                player.SetPlayingHand(i % 2 == 0);
                var teamRacket = EquipmentAssetView.LoadRacket(i < 2 ? Team.A : Team.B) ?? racket;
                if (teamRacket != null) player.AttachRacket((GameObject)PrefabUtility.InstantiatePrefab(teamRacket));
                // Save a reference-pose prefab; the review harness alone applies diagnostic poses.
                string path = "Assets/MotionTennis/Prefabs/Players/" + (PlayerSlot)(i + 1) + ".prefab";
                if (!File.Exists(path)) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            var rigs = new TeamCameraRig[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "Team A camera" : "Team B camera");
                var camera = go.AddComponent<Camera>(); camera.rect = new Rect(0, i == 0 ? .5f : 0, 1, .5f);
                camera.nearClipPlane = .1f; camera.farClipPlane = 150; camera.backgroundColor = new Color(.28f,.42f,.46f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                if (i == 0) go.AddComponent<AudioListener>();
                rigs[i] = go.AddComponent<TeamCameraRig>(); rigs[i].Configure(i == 0 ? Team.A : Team.B);
            }
            var sun = new GameObject("Review sunlight").AddComponent<Light>(); sun.type = LightType.Directional;
            sun.intensity = 1.15f; sun.transform.rotation = Quaternion.Euler(48, -32, 0);
            RenderSettings.ambientLight = new Color(.52f, .57f, .60f);
            var world = new GameObject("One shared character review world").AddComponent<SharedMatchWorld>();
            var ballReference = new GameObject("Unused ball reference / no renderer").transform;
            world.Configure(anchors, roots, ballReference, rigs);
            var canvas = new GameObject("Review instructions", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = .5f;
            var text = new GameObject("Instructions", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(canvas.transform, false); text.font = TMP_Settings.defaultFontAsset; text.fontSize = 25;
            text.color = Color.white; text.outlineWidth = .2f; text.raycastTarget = false;
            var rect = text.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(24,-14); rect.sizeDelta = new Vector2(1800,120);
            var labelAnchors = new Transform[4]; var labels = new TMP_Text[8];
            for (int view = 0; view < 2; view++) for (int slot = 0; slot < 4; slot++)
            {
                labelAnchors[slot] = players[slot].NameplateAnchor;
                var label = new GameObject("Optional " + (PlayerSlot)(slot + 1) + " / view " + view, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                label.transform.SetParent(canvas.transform,false); label.font = TMP_Settings.defaultFontAsset; label.fontSize = 23;
                label.alignment = TextAlignmentOptions.Center; label.text = ((PlayerSlot)(slot + 1)).ToString();
                label.color = slot < 2 ? MotionTennisTheme.Hex("37AAA5") : MotionTennisTheme.Hex("EE9C82");
                label.outlineWidth = .3f; label.raycastTarget = false;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(90,36); labels[view * 4 + slot] = label;
            }
            var overlay = canvas.gameObject.AddComponent<AvatarNameplateOverlay>();
            overlay.Configure(new[] { rigs[0].Camera, rigs[1].Camera }, labelAnchors, labels, canvas.GetComponent<RectTransform>());
            var review = world.gameObject.AddComponent<CharacterRigReview>(); review.Configure(world,players,text); review.ConfigureNameplates(overlay);
            world.SetFrame(MockMatchProvider.CreateFixture(MockFixture.Ready)); world.RefreshForReview();
            foreach (var player in players) player.ReadyPose();
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
            Debug.Log("Character review scene/prefabs created. Run the visual, grip and deformation acceptance yourself; generation is not verification.");
        }
    }
}
