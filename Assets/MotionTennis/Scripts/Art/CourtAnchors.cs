using UnityEngine;

namespace MotionTennis.Presentation
{
    public sealed class CourtAnchors : MonoBehaviour
    {
        public CourtArtSettings ArtSettings;
        public Transform NearBaseline;
        public Transform FarBaseline;
        public Transform NetCenter;
        public Transform NearCamera;
        public Transform FarCamera;
        public Transform[] SinglesCorners;
        public Transform[] DoublesCorners;
    }
}
