using UnityEngine;

namespace MotionTennis.Presentation
{
    // The shell polls once; only this component writes the shared world, before either camera renders.
    [DefaultExecutionOrder(0)]
    public sealed class SharedMatchWorld : MonoBehaviour
    {
        public const float BallProxyReferenceRadiusM = .08f;
        private float unassistedBallRadius = BallProxyReferenceRadiusM;
        private bool ballVisibilityAssist = true;
        [SerializeField] private CourtAnchors court;
        [SerializeField] private Transform[] avatarRoots;
        [SerializeField] private Transform ballRoot;
        [SerializeField] private TeamCameraRig[] cameras;
        [SerializeField, Min(.0335f)] private float visualBallRadius = .085f;
        [SerializeField, Range(2, 10)] private float minimumBallDiameterPixels = 4;
        private PresentationFrame pending;
        private readonly bool[] visibleSlots = new bool[4];
        public PresentationFrame LastFrame { get; private set; }
        public Transform[] AvatarRoots => avatarRoots;
        public Transform BallRoot => ballRoot;
        public CourtAnchors Court => court;
        public TeamCameraRig[] Cameras => cameras;
        public int AppliedRenderFrame { get; private set; } = -1;
        public int ApplyCount { get; private set; }
        private void Awake()
        {
            var equipment = GetComponent<EquipmentWorldPresentation>() ?? gameObject.AddComponent<EquipmentWorldPresentation>();
            equipment.Configure(this);
        }
        // Visual sizing only; never writes to the snapshot/simulator collision radius.
        public void ConfigureVisualBall(float radiusM, bool assist) { unassistedBallRadius = radiusM; ballVisibilityAssist = assist; }

        public void Configure(CourtAnchors anchors, Transform[] roots, Transform ball, TeamCameraRig[] rigs)
        { court = anchors; avatarRoots = roots; ballRoot = ball; cameras = rigs; }
        public void SetFrame(PresentationFrame frame) => pending = frame;
        private void LateUpdate()
        {
            if (AppliedRenderFrame == Time.frameCount) return;
            Apply(Time.deltaTime);
        }
        public void RefreshForReview() => Apply(0);
        private void Apply(float dt)
        {
            LastFrame = pending; AppliedRenderFrame = Time.frameCount; ApplyCount++;
            System.Array.Clear(visibleSlots,0,visibleSlots.Length);
            if (pending != null) foreach (var avatar in pending.Snapshot.Avatars)
            {
                int slot = (int)avatar.Slot-1;
                if (slot >= 0 && slot < visibleSlots.Length) visibleSlots[slot] = true;
            }
            for (int i = 0; i < avatarRoots.Length; i++)
            {
                bool visible = i < visibleSlots.Length && visibleSlots[i];
                if (avatarRoots[i].gameObject.activeSelf != visible) avatarRoots[i].gameObject.SetActive(visible);
            }
            if (ballRoot.gameObject.activeSelf != (pending != null)) ballRoot.gameObject.SetActive(pending != null);
            if (pending != null)
            {
                foreach (var avatar in pending.Snapshot.Avatars)
                {
                    int index = (int)avatar.Slot - 1;
                    if (index < 0 || index >= avatarRoots.Length) continue;
                    var root = avatarRoots[index];
                    root.position = CourtSpace.ToUnity(avatar.PositionM);
                    var q = Quaternion.AngleAxis(avatar.HeadingRad * Mathf.Rad2Deg, Vector3.up);
                    root.rotation = CourtSpace.ToUnityRotation(q.x, q.y, q.z, q.w);
                }
                ballRoot.position = CourtSpace.ToUnity(pending.Snapshot.Ball.PositionM);
            }
            foreach (var rig in cameras) rig.Present(pending, court, avatarRoots, ballRoot, dt);
            if (pending == null) return;
            // Size one shared proxy for the most distant camera, never a separate ball per view.
            float radius = ballVisibilityAssist ? Mathf.Max(visualBallRadius,unassistedBallRadius) : unassistedBallRadius;
            if (ballVisibilityAssist) foreach (var rig in cameras)
            {
                float depth = rig.transform.InverseTransformPoint(ballRoot.position).z;
                float pixelHeight = Mathf.Max(1, rig.Camera.pixelHeight);
                radius = Mathf.Max(radius, minimumBallDiameterPixels * Mathf.Max(0, depth) *
                    Mathf.Tan(rig.Camera.fieldOfView * .5f * Mathf.Deg2Rad) / pixelHeight);
            }
            // Readability proxy only; snapshot radius and authoritative geometry are untouched.
            ballRoot.localScale = Vector3.one * (radius / BallProxyReferenceRadiusM);
        }
    }
}
