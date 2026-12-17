using UnityEngine;

namespace MotionTennis.Presentation
{
    [CreateAssetMenu(menuName = "Motion Tennis/Equipment Presentation Settings")]
    public sealed class EquipmentPresentationSettings : ScriptableObject
    {
        public bool VisibilityAssist = true;
        public bool GroundMarker = true;
        public bool BallTrail = true;
        public bool ImpactFlash = true;
        public bool BounceDust = true;
        [Range(.03f, .3f)] public float TrailSeconds = .16f;
        [Range(.005f, .12f)] public float TrailWidthM = .065f;
        [Range(.05f, .3f)] public float ImpactSeconds = .16f;
        [Range(.1f, .4f)] public float DustSeconds = .22f;
        [Range(.01f, .08f)] public float GroundHeightM = .03f;
        [Range(2, 32)] public int PoolSize = 12;
        public static EquipmentPresentationSettings Load() => Resources.Load<EquipmentPresentationSettings>("MotionTennis/Equipment/EquipmentPresentationSettings");
    }
}
