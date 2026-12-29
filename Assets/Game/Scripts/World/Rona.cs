using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Akik
{
    /// <summary>A colour grade: how one mood of the land looks once the picture is finished.</summary>
    public struct Rona
    {
        public float exposure, contrast, saturation, warmth, tint, glow;
        /// <summary>Colour of the dark, middle and bright parts. The fourth number lifts or lowers them.</summary>
        public Vector4 dark, middle, bright;

        /// <summary>Kawali without its memory: pale and violet.</summary>
        public static readonly Rona Lupa = new() { exposure = 0.45f, contrast = 8, saturation = -22, warmth = -8, tint = 6, glow = 0.3f, dark = new(0.95f, 0.93f, 1.12f, 0.02f), middle = new(1, 0.98f, 1.03f, 0), bright = new(1.02f, 1, 1, 0) };
        /// <summary>The land remembers: gold in the light, teal in the shade.</summary>
        public static readonly Rona Ingat = new() { exposure = 0.6f, contrast = 15, saturation = 8, warmth = 5, tint = 2, glow = 0.35f, dark = new(0.9f, 1.02f, 1.1f, 0.01f), middle = new(1.02f, 1, 0.97f, 0), bright = new(1.08f, 1.01f, 0.9f, 0) };
        /// <summary>The evening of Mode Arcade: burning light over blue shade.</summary>
        public static readonly Rona Senja = new() { exposure = 0.5f, contrast = 20, saturation = 12, warmth = 10, tint = 6, glow = 0.55f, dark = new(0.88f, 0.92f, 1.2f, 0.01f), middle = new(1.05f, 0.98f, 0.98f, 0), bright = new(1.14f, 0.99f, 0.84f, 0) };
        /// <summary>Rain, storm and mist: steel.</summary>
        public static readonly Rona Mendung = new() { exposure = 0.35f, contrast = 10, saturation = -24, warmth = -14, tint = 0, glow = 0.3f, dark = new(0.93f, 1, 1.08f, 0), middle = new(0.97f, 1, 1.03f, 0), bright = new(0.98f, 1, 1.03f, 0) };
        /// <summary>Gua Akik: green-blue dark in which lamps and stones burn.</summary>
        public static readonly Rona Guha = new() { exposure = 0.35f, contrast = 24, saturation = 10, warmth = -4, tint = -4, glow = 0.7f, dark = new(0.86f, 1.02f, 1.12f, 0), middle = new(1, 1, 1, 0), bright = new(1.1f, 1.02f, 0.9f, 0) };

        public static Rona Lerp(Rona a, Rona b, float t) => new()
        {
            exposure = Mathf.Lerp(a.exposure, b.exposure, t),
            contrast = Mathf.Lerp(a.contrast, b.contrast, t),
            saturation = Mathf.Lerp(a.saturation, b.saturation, t),
            warmth = Mathf.Lerp(a.warmth, b.warmth, t),
            tint = Mathf.Lerp(a.tint, b.tint, t),
            glow = Mathf.Lerp(a.glow, b.glow, t),
            dark = Vector4.Lerp(a.dark, b.dark, t),
            middle = Vector4.Lerp(a.middle, b.middle, t),
            bright = Vector4.Lerp(a.bright, b.bright, t),
        };

        /// <summary>The profile needs all four effects; WorldBuilder.Look adds them.</summary>
        public readonly void Apply(VolumeProfile profile)
        {
            profile.TryGet(out ColorAdjustments colour);
            colour.postExposure.Override(exposure);
            colour.contrast.Override(contrast);
            colour.saturation.Override(saturation);
            profile.TryGet(out WhiteBalance white);
            white.temperature.Override(warmth);
            white.tint.Override(tint);
            profile.TryGet(out ShadowsMidtonesHighlights tones);
            tones.shadows.Override(dark);
            tones.midtones.Override(middle);
            tones.highlights.Override(bright);
            profile.TryGet(out Bloom bloom);
            bloom.intensity.Override(glow);
        }
    }
}
