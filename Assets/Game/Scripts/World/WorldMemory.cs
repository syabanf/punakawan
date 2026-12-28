using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Akik
{
    /// <summary>The land's mood. Every synchronised landmark lifts the violet fog and returns colour; the weather passes over it.</summary>
    public class WorldMemory : MonoBehaviour
    {
        public static WorldMemory I { get; private set; }

        [SerializeField] Volume volume;
        [SerializeField] Light sun;

        const int Landmarks = 7;
        static readonly Color Haze = Palette.Hex("A6AAB4"), ClearAir = Palette.Hex("DDBFA6"), CaveAir = Palette.Hex("1B1C2A"), Smoke = Palette.Hex("8F7C90"), RedSun = Palette.Hex("FFB27A"), Overcast = Palette.Hex("8D97A3");
        static readonly Color CaveGlow = Palette.Hex("5A5C78");
        static readonly int Air = Shader.PropertyToID("_Udara");
        Color sky, horizon, ground;
        ColorAdjustments grade;
        float memory, fire;

        public void Bind(Volume v, Light l)
        {
            volume = v;
            sun = l;
        }

        void Awake()
        {
            I = this;
            volume.profile.TryGet(out grade);
            sky = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
        }

        static float Goal => Mathf.Clamp01(SaveSystem.Data.synced.Count / (float)Landmarks);

        public void ShowSaved() => memory = Goal;

        /// <summary>The evening of the sky mode: a low sun behind violet smoke.</summary>
        public void Burn() => (memory, fire) = (1, 1);

        /// <summary>The smoke clears, down to a share of it.</summary>
        public void Calm(float left = 0)
        {
            float from = fire;
            StartCoroutine(Ease.Tween(4, t => fire = Mathf.Lerp(from, left, t), Ease.InOut));
        }

        public void Restore()
        {
            StopAllCoroutines();
            float from = memory;
            StartCoroutine(Ease.Tween(4, t => memory = Mathf.Lerp(from, Goal, t), Ease.InOut));
        }

        /// <summary>One sky out of four things: what the land remembers, the evening of the siege, the weather and the dark of the cave.</summary>
        void LateUpdate()
        {
            var weather = Cuaca.I;
            float dark = Cave.Dark, gloom = weather.Gloom, flash = weather.Flash;
            grade.saturation.Override(Mathf.Lerp(Mathf.Lerp(-8, 12, memory), -4, fire) - 16 * gloom);
            var tint = Color.Lerp(Color.Lerp(new Color(0.94f, 0.95f, 1), new Color(1, 0.98f, 0.94f), memory), new Color(1, 0.95f, 0.92f), fire);
            grade.colorFilter.Override(Color.Lerp(tint, new Color(0.9f, 0.96f, 1), gloom));

            var air = Color.Lerp(Color.Lerp(Haze, ClearAir, memory), Smoke, fire);
            air = Color.Lerp(air, Overcast * (1 - 0.45f * weather.Storm), gloom) + Color.white * (flash * 0.25f);
            RenderSettings.fogColor = Color.Lerp(air, CaveAir, dark);
            float thick = Mathf.Lerp(Mathf.Lerp(0.0015f, 0.0009f, memory), 0.0017f, fire) + 0.0085f * weather.Mist + 0.0022f * weather.Rain;
            RenderSettings.fogDensity = Mathf.Lerp(thick, 0.011f, dark);
            // Ground mist and shafts of sunlight for the Udara pass.
            Shader.SetGlobalVector(Air, new Vector4(Mathf.Lerp(0.005f, 0.003f, memory) + 0.03f * weather.Mist, Mathf.Lerp(0.2f, 0.26f, memory) * (1 - 0.8f * gloom)) * (1 - dark));

            sun.color = Color.Lerp(Color.Lerp(Color.Lerp(new Color(1, 0.86f, 0.72f), Palette.SunWarm, memory), RedSun, fire), Overcast, gloom * 0.8f);
            sun.intensity = (Mathf.Lerp(2.7f, 3.2f, memory) * (1 - 0.78f * gloom) + flash * 2.5f) * (1 - dark);
            // Clouds scatter the light, so shadows soften.
            sun.shadowStrength = Mathf.Lerp(0.97f, 0.62f, gloom);
            var veil = Color.Lerp(Color.white, new Color(0.8f, 0.88f, 1), gloom) * (1 + 0.45f * gloom - 0.15f * weather.Storm + flash);
            RenderSettings.ambientSkyColor = Color.Lerp(sky * veil, CaveGlow, dark);
            RenderSettings.ambientEquatorColor = Color.Lerp(horizon * veil, CaveGlow, dark);
            RenderSettings.ambientGroundColor = Color.Lerp(ground * veil, CaveGlow, dark);
            RenderSettings.reflectionIntensity = (1 - 0.9f * dark) * (1 - 0.35f * gloom);
        }
    }
}
