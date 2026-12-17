using UnityEngine;

namespace MotionTennis.Presentation
{
    [CreateAssetMenu(menuName = "Motion Tennis/Player Appearance Library")]
    public sealed class PlayerAppearanceLibrary : ScriptableObject
    {
        public Material BodyMaterial;
        public Texture2D Atlas;
        public static PlayerAppearanceLibrary Load() => Resources.Load<PlayerAppearanceLibrary>("MotionTennis/Players/PlayerAppearanceLibrary");
    }
}
