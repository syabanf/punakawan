using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Art bible. Style: the Galuh highlands around 1371 at golden hour, timber, thatch and stone; polished akik is the only
    /// saturated, glowing material. Mood: low western sun, violet fog where memory is lost.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Cream = Hex("F3EBDA");
        public static readonly Color Ink = Hex("1B1D2C");
        public static readonly Color Indigo = Hex("2B2F4A");
        public static readonly Color Maroon = Hex("7C2436");
        public static readonly Color Gold = Hex("F2B34C");
        public static readonly Color Red = Hex("D8493A");
        public static readonly Color Fog = Hex("7E76A8");
        public static readonly Color FogDeep = Hex("4A4370");
        public static readonly Color Dusk = Hex("E8B48C");
        public static readonly Color SunWarm = Hex("FFDDB0");
        public static readonly Color SkyCool = Hex("6E7FA8");
        public static readonly Color GroundWarm = Hex("6B4E45");

        public static readonly Color Hijau = Hex("2FBF71");
        public static readonly Color Merah = Hex("E2442F");
        public static readonly Color Kalimaya = Hex("9FD8F2");
        public static readonly Color Pancawarna = Hex("F0A23A");
        public static readonly Color Kabut = Hex("8A5CF0");

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        public static Color Alpha(this Color c, float a) => new(c.r, c.g, c.b, a);
    }
}
