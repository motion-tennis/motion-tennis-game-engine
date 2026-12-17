using System;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // Independent cosmetic hierarchy. No contact, locomotion, rule or networking authority.
    public sealed class TennisPlayerVisual : MonoBehaviour
    {
        [SerializeField] private Transform[] joints;
        [SerializeField] private Quaternion[] referenceRotations;
        [SerializeField] private Transform leftGrip, rightGrip, torso, identityPatch, nameplateAnchor;
        [SerializeField] private Transform leftUpperArm, leftLowerArm, rightUpperArm, rightLowerArm;
        [SerializeField] private Transform facingForward, basisUp, basisRight;
        [SerializeField] private bool rightHand = true;
        [SerializeField] private string variant;
        [SerializeField] private GameObject separateRacket;
        [SerializeField] private Material sharedBodyMaterial;
        internal PlayerMotionPresentation MotionOwner { get; set; }
        public Transform[] Joints => joints;
        public Transform Joint(string name)
        {
            foreach (var bone in joints) if (bone.name == name) return bone;
            throw new InvalidOperationException("Missing player joint " + name);
        }
        public Quaternion BodyFrameRotation => transform.rotation * Quaternion.Inverse(FacingCorrection);
        public string Variant => variant;
        public Transform LeftGrip => leftGrip;
        public Transform RightGrip => rightGrip;
        public Transform NeutralTorso => torso;
        public Transform IdentityPatch => identityPatch;
        public Transform NameplateAnchor => nameplateAnchor;
        public bool RightHand => rightHand;
        public EquipmentAssetView Racket => separateRacket!=null?separateRacket.GetComponent<EquipmentAssetView>():null;
        private void Awake()
        {
            ApplySharedAppearance();
            // One procedural pose owner; no simultaneous Animator/root-motion writer.
            var animator = GetComponentInChildren<Animator>(true);
            if (animator != null) { animator.applyRootMotion = false; animator.enabled = false; }
        }
        public void ConfigureAppearance(Material shared) { sharedBodyMaterial = shared; BindBodyMaterial(shared); }
        public void ApplySharedAppearance()
        {
            var library = PlayerAppearanceLibrary.Load();
            BindBodyMaterial(library != null && library.BodyMaterial != null ? library.BodyMaterial : sharedBodyMaterial);
        }
        private void BindBodyMaterial(Material material)
        {
            if (material == null) { Debug.LogWarning("Athlete atlas material missing. Reimport Character Family.",this); return; }
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int count = skin.sharedMesh != null ? skin.sharedMesh.subMeshCount : 1;
                var existing = skin.sharedMaterials;
                bool same = existing.Length == count;
                for (int i = 0; i < existing.Length && same; i++) same = existing[i] == material;
                if (same) continue;
                var materials = new Material[count]; for (int i = 0; i < count; i++) materials[i] = material;
                skin.sharedMaterials = materials;
            }
        }
        public bool HasHumanoidAvatar
        {
            get { var animator = GetComponentInChildren<Animator>(true); return animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman; }
        }
        public void Configure(string id, Transform[] bones, Transform left, Transform right, Transform body,
            Transform patch, Transform label, Transform upperL, Transform lowerL, Transform upperR, Transform lowerR,
            Transform forward, Transform up, Transform positiveX)
        {
            variant = id; joints = bones; referenceRotations = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) referenceRotations[i] = bones[i].localRotation;
            leftGrip = left; rightGrip = right; torso = body; identityPatch = patch; nameplateAnchor = label;
            leftUpperArm = upperL; leftLowerArm = lowerL; rightUpperArm = upperR; rightLowerArm = lowerR;
            facingForward = forward; basisUp = up; basisRight = positiveX;
        }
        // Inspect the named basis probes; a proper rotation may correct asset facing without a negative scale.
        public Quaternion FacingCorrection
        {
            get
            {
                if (facingForward == null || basisUp == null) return Quaternion.identity;
                var forward = transform.InverseTransformPoint(facingForward.position);
                var up = transform.InverseTransformPoint(basisUp.position);
                return forward.sqrMagnitude > .5f && up.sqrMagnitude > .5f ? Quaternion.Inverse(Quaternion.LookRotation(forward, up)) : Quaternion.identity;
            }
        }
        public bool HasPositiveBasis => facingForward != null && basisUp != null && basisRight != null &&
            Vector3.Dot(Vector3.Cross(transform.InverseTransformPoint(basisUp.position),
                transform.InverseTransformPoint(facingForward.position)), transform.InverseTransformPoint(basisRight.position)) > .5f;
        public void SetPlayingHand(bool useRight)
        {
            var requestedSocket = useRight ? rightGrip : leftGrip;
            if (rightHand == useRight && separateRacket != null && separateRacket.transform.parent == requestedSocket) return;
            rightHand = useRight;
            if (separateRacket == null) return;
            var socket = useRight ? rightGrip : leftGrip;
            var equipment = separateRacket.GetComponent<EquipmentAssetView>();
            if (equipment != null) { equipment.MountTo(socket,useRight); return; }
            separateRacket.transform.SetParent(socket, false);
            separateRacket.transform.localPosition = Vector3.zero;
            separateRacket.transform.localRotation = Quaternion.identity;
            separateRacket.transform.localScale = Vector3.one;
        }
        public void AttachRacket(GameObject racket)
        {
            if (separateRacket != null && separateRacket != racket)
            { separateRacket.SetActive(false); if (Application.isPlaying) Destroy(separateRacket); else DestroyImmediate(separateRacket); }
            else foreach (var socket in new[] { leftGrip, rightGrip })
            {
                if (socket == null) continue;
                foreach (Transform child in socket)
                    if (child.gameObject != racket && (child.name.StartsWith("SeparateRacket",StringComparison.Ordinal) || child.GetComponent<EquipmentAssetView>() != null))
                    { child.gameObject.SetActive(false); if (Application.isPlaying) Destroy(child.gameObject); else DestroyImmediate(child.gameObject); }
            }
            separateRacket = racket; SetPlayingHand(rightHand);
        }
        [ContextMenu("Motion Tennis/Reference T Pose")]
        public void ReferencePose()
        {
            if (Application.isPlaying && MotionOwner != null) { MotionOwner.SetReviewPose(PlayerMotionReviewPose.Reference); return; }
            RestoreReferencePose();
        }
        internal void RestoreReferencePose()
        {
            if (joints == null || referenceRotations == null) return;
            for (int i = 0; i < joints.Length; i++) if (joints[i] != null) joints[i].localRotation = referenceRotations[i];
        }
        private void Rotate(Transform bone, Vector3 avatarAxis, float degrees)
        {
            if (bone == null) return;
            var axis = transform.TransformDirection(Quaternion.Inverse(FacingCorrection) * avatarAxis);
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
        [ContextMenu("Motion Tennis/Preview Ready Pose")]
        public void ReadyPose()
        {
            if (Application.isPlaying && MotionOwner != null) { MotionOwner.SetReviewPose(PlayerMotionReviewPose.Ready); return; }
            ReferencePose();
            Rotate(leftUpperArm, Vector3.forward, 58); Rotate(rightUpperArm, Vector3.forward, -58);
            Rotate(leftLowerArm, Vector3.up, 35); Rotate(rightLowerArm, Vector3.up, -35);
        }
        [ContextMenu("Motion Tennis/Preview Overhead Right")]
        public void OverheadRight() { SetPlayingHand(true); if (Application.isPlaying && MotionOwner != null) { MotionOwner.SetReviewPose(PlayerMotionReviewPose.OverheadRight); return; } OverheadPose(); }
        [ContextMenu("Motion Tennis/Preview Overhead Left")]
        public void OverheadLeft() { SetPlayingHand(false); if (Application.isPlaying && MotionOwner != null) { MotionOwner.SetReviewPose(PlayerMotionReviewPose.OverheadLeft); return; } OverheadPose(); }
        private void OverheadPose()
        {
            ReadyPose(); var upper = rightHand ? rightUpperArm : leftUpperArm;
            Rotate(upper, Vector3.forward, rightHand ? 130 : -130);
            Rotate(rightHand ? rightLowerArm : leftLowerArm, Vector3.up, rightHand ? 20 : -20);
        }
        [ContextMenu("Motion Tennis/Preview Forehand")]
        public void ForehandPose()
        {
            if (Application.isPlaying && MotionOwner != null) { MotionOwner.SetReviewPose(PlayerMotionReviewPose.Forehand); return; }
            ReadyPose(); Rotate(rightHand ? rightUpperArm : leftUpperArm, Vector3.forward, rightHand ? 28 : -28);
            Rotate(rightHand ? rightUpperArm : leftUpperArm, Vector3.up, rightHand ? -50 : 50);
        }
        [ContextMenu("Motion Tennis/Preview Backhand")]
        public void BackhandPose()
        { if (Application.isPlaying && MotionOwner != null) { MotionOwner.SetReviewPose(PlayerMotionReviewPose.Backhand); return; } ReadyPose(); Rotate(rightHand ? rightUpperArm : leftUpperArm, Vector3.up, rightHand ? 85 : -85); }
        // Deterministic cosmetic sampling only. The simulator still supplies every outgoing ball.
        public void PresentPreviewSwing(double age, bool overhead)
        {
            // Legacy edit-time preview only. A live driver must never receive a second bone writer.
            if (Application.isPlaying && MotionOwner != null) return;
            ReadyPose();
            float amount = age >= 0 && age < .32 ? Mathf.Sin((float)(age / .32) * Mathf.PI) : 0;
            var upper = rightHand ? rightUpperArm : leftUpperArm;
            Rotate(upper, Vector3.forward, (rightHand ? 1 : -1) * amount * (overhead ? 130 : 35));
            Rotate(upper, Vector3.up, (rightHand ? -1 : 1) * amount * 65);
        }
        [ContextMenu("Motion Tennis/Toggle Playing Hand")]
        private void ToggleHand() => SetPlayingHand(!rightHand);
    }
}
