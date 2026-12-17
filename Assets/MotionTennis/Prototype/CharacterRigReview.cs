using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MotionTennis.Presentation
{
    public enum CharacterReviewPose { Reference, Ready, Forehand, Backhand, OverheadLeft, OverheadRight }
    // User-operated acceptance harness, not a simulator or an automatically executed test.
    [DefaultExecutionOrder(-60)]
    public sealed class CharacterRigReview : MonoBehaviour
    {
        [SerializeField] private SharedMatchWorld world;
        [SerializeField] private TennisPlayerVisual[] players;
        [SerializeField] private TMP_Text instructions;
        [SerializeField] private CharacterReviewPose pose = CharacterReviewPose.Ready;
        [SerializeField] private AvatarNameplateOverlay nameplates;
        private PresentationFrame fixture;
        private ContactEffectKind? diagnostic;
        private ulong diagnosticBatch;
        private double diagnosticUntil;
        private PlayerMotionPresentation[] motion;
        private void Awake()
        {
            motion = new PlayerMotionPresentation[players.Length];
            // Refresh old saved art-review instances after an FBX axis/racket revision.
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                players[i].transform.localRotation = players[i].FacingCorrection;
                var asset = EquipmentAssetView.LoadRacket(i < 2 ? Team.A : Team.B);
                if (asset != null) players[i].AttachRacket(Instantiate(asset));
                motion[i] = players[i].GetComponent<PlayerMotionPresentation>() ?? players[i].gameObject.AddComponent<PlayerMotionPresentation>();
                motion[i].Configure(world,(PlayerSlot)(i+1),players[i]);
            }
        }
        public void Configure(SharedMatchWorld target, TennisPlayerVisual[] characters, TMP_Text label)
        { world = target; players = characters; instructions = label; }
        public void ConfigureNameplates(AvatarNameplateOverlay overlay) => nameplates = overlay;
        public void SelectPose(CharacterReviewPose value) => pose = value;
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) pose = CharacterReviewPose.Reference;
            if (keyboard.digit2Key.wasPressedThisFrame) pose = CharacterReviewPose.Ready;
            if (keyboard.digit3Key.wasPressedThisFrame) pose = CharacterReviewPose.Forehand;
            if (keyboard.digit4Key.wasPressedThisFrame) pose = CharacterReviewPose.Backhand;
            if (keyboard.digit5Key.wasPressedThisFrame) pose = CharacterReviewPose.OverheadLeft;
            if (keyboard.digit6Key.wasPressedThisFrame) pose = CharacterReviewPose.OverheadRight;
            if (keyboard.nKey.wasPressedThisFrame && nameplates != null) nameplates.ShowLabels = !nameplates.ShowLabels;
            if (keyboard.eKey.wasPressedThisFrame) diagnostic = ContactEffectKind.RacketContact;
            if (keyboard.bKey.wasPressedThisFrame) diagnostic = ContactEffectKind.GroundBounce;
        }
        private void LateUpdate()
        {
            if (fixture == null) fixture = MockMatchProvider.CreateFixture(MockFixture.Ready);
            world.SetFrame(fixture);
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                if (player == null) continue;
                var review = pose == CharacterReviewPose.Reference ? PlayerMotionReviewPose.Reference : pose == CharacterReviewPose.Ready ? PlayerMotionReviewPose.Ready :
                    pose == CharacterReviewPose.Forehand ? PlayerMotionReviewPose.Forehand : pose == CharacterReviewPose.Backhand ? PlayerMotionReviewPose.Backhand :
                    pose == CharacterReviewPose.OverheadLeft ? PlayerMotionReviewPose.OverheadLeft : PlayerMotionReviewPose.OverheadRight;
                motion[i].SetReviewPose(review);
            }
            if (diagnostic.HasValue)
            {
                var effects = world.GetComponent<ContactEffectsPresentation>();
                if (effects != null)
                {
                    ulong batch = ++diagnosticBatch;
                    var item = new ContactEffectEvent(new VisualEventKey(fixture.Snapshot.GameSessionId,99,batch,0),diagnostic.Value,
                        ContactEffectOrigin.LocalPreview,fixture.Snapshot.Ball.PositionM);
                    var local = new PresentationFrame(fixture.Snapshot,99,batch,Array.Empty<VisualEvent>(),
                        new HudProjection("Diagnostic equipment effects",Array.Empty<SlotHudStatus>(),unscoredPractice:true),new[] { item });
                    effects.Submit(local,SessionMode.LocalPreview,false); diagnostic = null; diagnosticUntil = Time.unscaledTimeAsDouble + .7;
                }
            }
            if (instructions != null) instructions.text = "CHARACTER ART REVIEW / " + pose +
                "\n1 T-Pose / 2 Ready / 3 Forehand / 4 Backhand / 5 Left overhead / 6 Right overhead\n" +
                "N: labels / E: DIAGNOSTIC flash / B: DIAGNOSTIC dust (no gameplay hit)\n" +
                (Time.unscaledTimeAsDouble < diagnosticUntil ? "DIAGNOSTIC EFFECT ONLY / no hit or point awarded" : "Team A above / Team B below. Acceptance is unverified.");
        }
    }
}
