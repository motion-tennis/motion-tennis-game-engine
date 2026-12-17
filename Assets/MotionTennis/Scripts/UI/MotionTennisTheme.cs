using TMPro;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [CreateAssetMenu(menuName = "Motion Tennis/Presentation Theme")]
    public sealed class MotionTennisTheme : ScriptableObject
    {
        public Color Ink = Hex("142F3A");
        public Color Paper = Hex("F6F3EB");
        public Color Surface = Hex("FFFEFA");
        public Color MutedInk = Hex("52636B");
        public Color Border = Hex("D5DBD6");
        public Color TeamA = Hex("37AAA5");
        public Color TeamB = Hex("EE9C82");
        public Color Primary = Hex("E0EF58");
        public Color Ready = Hex("1D7254");
        public Color Error = Hex("AB393D");
        public TMP_FontAsset Font;
        public Vector2 ReferenceResolution = new Vector2(1920, 1080);
        public float BodySize = 30;
        public float TitleSize = 48;
        public float SupportingSize = 24;

        public static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value.TrimStart('#'), out var color);
            return color;
        }
    }
}
