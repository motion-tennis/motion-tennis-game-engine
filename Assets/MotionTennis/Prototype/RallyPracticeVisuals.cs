using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotionTennis.Presentation
{
    // Cosmetic only: no collider, hit callback or dependency from the simulation to this class.
    internal sealed class RallyPracticeVisuals : IDisposable
    {
        private readonly List<GameObject> generated = new List<GameObject>();
        private readonly List<(GameObject child, bool active)> original = new List<(GameObject, bool)>();
        private readonly List<Material> materials = new List<Material>();
        private readonly Transform[] rackets = new Transform[4];
        private readonly TennisPlayerVisual[] players = new TennisPlayerVisual[4];
        private readonly PlayerMotionPresentation[] motion = new PlayerMotionPresentation[4];
        public string Warning { get; private set; } = "";
        public bool TryGetPlayer(PlayerSlot slot,out TennisPlayerVisual player,out PlayerMotionPresentation driver)
        {
            int i=(int)slot-1;player=players[i];driver=motion[i];return player!=null&&driver!=null;
        }
        public RallyPracticeVisuals(SharedMatchWorld world, IEnumerable<PlayerBinding> bindings)
        {
            var roster = bindings.ToDictionary(p => p.Slot);
            var teamA = Material(new Color32(55, 170, 165, 255));
            var teamB = Material(new Color32(238, 156, 130, 255));
            var grip = Material(new Color32(20, 47, 58, 255));
            var head = Material(new Color32(224, 239, 88, 255));
            for (int i = 0; i < 4; i++)
            {
                var root = world.AvatarRoots[i];
                foreach (Transform child in root) { original.Add((child.gameObject, child.gameObject.activeSelf)); child.gameObject.SetActive(false); }
                var slot = (PlayerSlot)(i + 1);
                var character = Resources.Load<GameObject>("MotionTennis/Players/" + slot);
                var sourceVisual = character != null ? character.GetComponent<TennisPlayerVisual>() : null;
                if (sourceVisual != null && sourceVisual.HasHumanoidAvatar && sourceVisual.HasPositiveBasis)
                {
                    var holder = new GameObject("Step 09 / " + slot + " / original athlete"); generated.Add(holder);
                    holder.transform.SetParent(root, false);
                    holder.transform.localRotation = Quaternion.Euler(0, 180, 0);
                    var instance = UnityEngine.Object.Instantiate(character, holder.transform, false);
                    var player = instance.GetComponent<TennisPlayerVisual>(); players[i] = player;
                    instance.transform.localRotation = player.FacingCorrection;
                    player.SetPlayingHand(roster[slot].RightHand);
                    var racketAsset = EquipmentAssetView.LoadRacket(i < 2 ? Team.A : Team.B) ?? Resources.Load<GameObject>("MotionTennis/Players/SeparateRacket");
                    if (racketAsset != null) player.AttachRacket(UnityEngine.Object.Instantiate(racketAsset));
                    else Debug.LogWarning("Step 09 separate racket missing for " + slot + ". Reimport the character family.");
                    motion[i] = instance.GetComponent<PlayerMotionPresentation>() ?? instance.AddComponent<PlayerMotionPresentation>();
                    motion[i].Configure(world,slot,player);
                    continue;
                }
                string reason = character == null ? "model resource missing" : sourceVisual == null ? "model import component missing" :
                    !sourceVisual.HasHumanoidAvatar ? "Humanoid Avatar unavailable" : "asset basis invalid";
                if (string.IsNullOrEmpty(Warning)) Warning = "Character fallback: " + slot + " / " + reason + ". Reimport Character Family, then restart Play mode.";
                Debug.LogWarning("Step 09 " + slot + ": " + reason + ". Showing the capsule. Use Motion Tennis > Players > Report Imported Models.");
                var group = new GameObject("Rally Practice capsule / cosmetic"); generated.Add(group);
                group.transform.SetParent(root, false);
                group.transform.localRotation = Quaternion.Euler(0, 180, 0);
                Shape(PrimitiveType.Capsule, group.transform, new Vector3(0, .9f, 0), new Vector3(.65f, .9f, .65f), i < 2 ? teamA : teamB);
                var racket = new GameObject("Preview racket / no hit collider").transform;
                racket.SetParent(group.transform, false);
                bool right = roster[(PlayerSlot)(i + 1)].RightHand;
                racket.localPosition = new Vector3(right ? .48f : -.48f, 1.05f, .18f); rackets[i] = racket;
                var proxy = EquipmentAssetView.LoadRacket(i < 2 ? Team.A : Team.B,true);
                if (proxy != null)
                {
                    var model = UnityEngine.Object.Instantiate(proxy);
                    var view = model.GetComponent<EquipmentAssetView>();
                    if (view != null) view.MountTo(racket,right); else model.transform.SetParent(racket,false);
                    continue;
                }
                Shape(PrimitiveType.Cylinder, racket, new Vector3(0, 0, .2f), new Vector3(.055f, .22f, .055f), grip).localRotation = Quaternion.Euler(90, 0, 0);
                // Open rectangular racket head gives a distinct silhouette from either baseline.
                Shape(PrimitiveType.Cube, racket, new Vector3(-.2f, 0, .64f), new Vector3(.045f, .045f, .5f), head);
                Shape(PrimitiveType.Cube, racket, new Vector3(.2f, 0, .64f), new Vector3(.045f, .045f, .5f), head);
                Shape(PrimitiveType.Cube, racket, new Vector3(0, 0, .4f), new Vector3(.42f, .045f, .045f), head);
                Shape(PrimitiveType.Cube, racket, new Vector3(0, 0, .89f), new Vector3(.42f, .045f, .045f), head);
                Shape(PrimitiveType.Cube, racket, new Vector3(0, 0, .64f), new Vector3(.02f, .025f, .48f), grip);
            }
        }
        private Material Material(Color color)
        {
            var value = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            value.SetColor("_BaseColor", color); value.SetFloat("_Smoothness", .15f); materials.Add(value); return value;
        }
        private static Transform Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type); go.name = "Cosmetic " + type;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>(); collider.enabled = false; UnityEngine.Object.Destroy(collider);
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }
        public void Present(RallyPracticeSimulation simulation)
        {
            for (int i = 0; i < 4; i++)
            {
                double age = simulation.Seconds - simulation.LastSwingSeconds((PlayerSlot)(i + 1));
                if (players[i] != null)
                {
                    var slot = (PlayerSlot)(i+1);
                    // Simulation vectors are canonical, not Unity transform values.
                    var ball = simulation.BallPosition;
                    var localBall = Quaternion.Inverse(players[i].BodyFrameRotation)*(CourtSpace.ToUnity(new WorldVector(ball.x,ball.y,ball.z))-players[i].transform.position);
                    var style = simulation.LastSwingWasToss(slot) ? PlayerVisualStroke.Toss : simulation.LastSwingWasOverhead(slot) ? PlayerVisualStroke.Overhead :
                        localBall.x*(players[i].RightHand ? 1 : -1)<-.12f ? PlayerVisualStroke.Backhand : PlayerVisualStroke.Forehand;
                    motion[i].QueueLocalAttempt(simulation.LastSwingSeconds(slot),age,style);
                    continue;
                }
                float swing = age >= 0 && age < .3 ? Mathf.Sin((float)(age / .3) * Mathf.PI) : 0;
                rackets[i].localRotation = Quaternion.Euler(-60 * swing, 50 * swing, 0);
            }
        }
        public void Dispose()
        {
            foreach (var go in generated) if (go != null) { go.SetActive(false); UnityEngine.Object.Destroy(go); }
            foreach (var item in original) if (item.child != null) item.child.SetActive(item.active);
            foreach (var value in materials) UnityEngine.Object.Destroy(value);
        }
    }
}
