using UnityEngine;

namespace MotionTennis.Presentation
{
    public sealed class EquipmentAssetView : MonoBehaviour
    {
        [SerializeField] private Transform rightAxis, upAxis, forwardAxis, faceCenter, faceNormal, gripOrigin;
        [SerializeField] private bool racket;
        [SerializeField] private float nominalBallRadiusM = .0335f;
        [SerializeField] private Vector3 leftOffsetM, rightOffsetM, leftEulerDegrees, rightEulerDegrees;
        public bool IsRacket => racket;
        public float NominalBallRadiusM => nominalBallRadiusM;
        public Transform FaceCenter => faceCenter;
        public Transform GripOrigin => gripOrigin;
        public Vector3 FaceNormal => faceCenter != null && faceNormal != null ? (faceNormal.position - faceCenter.position).normalized : transform.up;
        public void Configure(bool isRacket, Transform x, Transform y, Transform z, Transform contact, Transform normal, Transform grip)
        { racket = isRacket; rightAxis = x; upAxis = y; forwardAxis = z; faceCenter = contact; faceNormal = normal; gripOrigin = grip; }
        public bool HasUsableBasis => rightAxis != null && upAxis != null && forwardAxis != null &&
            Vector3.Dot(Vector3.Cross(transform.InverseTransformPoint(upAxis.position), transform.InverseTransformPoint(forwardAxis.position)),
                transform.InverseTransformPoint(rightAxis.position)) > .5f;
        public Quaternion FacingCorrection => upAxis != null && forwardAxis != null ?
            Quaternion.Inverse(Quaternion.LookRotation(transform.InverseTransformPoint(forwardAxis.position), transform.InverseTransformPoint(upAxis.position))) : Quaternion.identity;
        // Offsets are explicit, in the chosen hand socket's metre frame. Neither hand uses a reflected scale.
        public void MountTo(Transform socket, bool rightHand)
        {
            transform.SetParent(socket, false);
            transform.localPosition = rightHand ? rightOffsetM : leftOffsetM;
            transform.localRotation = Quaternion.Euler(rightHand ? rightEulerDegrees : leftEulerDegrees) * FacingCorrection;
            transform.localScale = Vector3.one;
        }
        public static GameObject LoadRacket(Team team, bool proxy = false) => Resources.Load<GameObject>(
            "MotionTennis/Equipment/" + (proxy ? "RacketProxy" : team == Team.A ? "RacketTeal" : "RacketCoral"));
    }
}
