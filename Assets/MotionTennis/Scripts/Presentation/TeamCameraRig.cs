using UnityEngine;

namespace MotionTennis.Presentation
{
    [RequireComponent(typeof(Camera))]
    public sealed class TeamCameraRig : MonoBehaviour
    {
        [SerializeField] private Team team;
        [SerializeField, Min(1)] private float distanceBehindBaseline = 14;
        [SerializeField, Min(1)] private float elevation = 9;
        [SerializeField, Range(5, 60)] private float pitch = 20.5f;
        [SerializeField, Range(15, 80)] private float fieldOfView = 29;
        [SerializeField, Min(0)] private float smoothing = .18f;
        [SerializeField, Range(.01f, .2f)] private float frameMargin = .06f;
        private bool initialized, previousNear;
        private Vector3 velocity;
        public Team Team => team;
        public bool IsNearEnd { get; private set; }
        public PresentationFrame LastFrame { get; private set; }
        public int PresentedRenderFrame { get; private set; } = -1;
        public Camera Camera => GetComponent<Camera>();

        public void Configure(Team value) => team = value;

        public void Present(PresentationFrame frame, CourtAnchors court, Transform[] players, Transform ball, float dt)
        {
            LastFrame = frame;
            PresentedRenderFrame = Time.frameCount;
            if (frame == null) return;
            IsNearEnd = team == Team.A ? frame.Snapshot.TeamANearEnd : !frame.Snapshot.TeamANearEnd;
            var baseline = IsNearEnd ? court.NearBaseline.position : court.FarBaseline.position;
            var target = baseline + new Vector3(0, elevation, IsNearEnd ? -distanceBehindBaseline : distanceBehindBaseline);
            bool snap = !initialized || IsNearEnd != previousNear || dt <= 0 || smoothing <= 0;
            transform.position = snap ? target : Vector3.SmoothDamp(transform.position, target, ref velocity, smoothing, Mathf.Infinity, dt);
            // A court-end change snaps both rigs before rendering; the world and input frame never turn.
            transform.rotation = Quaternion.Euler(pitch, IsNearEnd ? 0 : 180, 0);
            if (snap) velocity = Vector3.zero;
            initialized = true; previousNear = IsNearEnd;
            // Fit near feet, heads, court corners and the actual high-ball sample to the short viewport.
            float required = fieldOfView;
            foreach (var corner in court.DoublesCorners) Include(corner.position, ref required);
            foreach (var player in players)
                if (player.gameObject.activeSelf) { Include(player.position, ref required); Include(player.position + Vector3.up * 2.05f, ref required); }
            Include(ball.position + Vector3.up * .12f, ref required);
            Include(ball.position - Vector3.up * .12f, ref required);
            Camera.fieldOfView = Mathf.Clamp(required, fieldOfView, 100);
        }

        private void Include(Vector3 point, ref float required)
        {
            var p = transform.InverseTransformPoint(point);
            if (p.z <= .01f) return;
            float tangent = Mathf.Max(Mathf.Abs(p.y) / p.z, Mathf.Abs(p.x) / (p.z * Camera.aspect));
            required = Mathf.Max(required, 2 * Mathf.Atan(tangent / (1 - 2 * frameMargin)) * Mathf.Rad2Deg);
        }
    }
}
