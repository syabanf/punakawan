using UnityEngine;
using UnityEngine.Rendering;

namespace Akik
{
    /// <summary>The land's mood. Every synchronised landmark lifts the violet fog and returns colour; the weather passes over it.</summary>
    public class WorldMemory : MonoBehaviour
    {
        public static WorldMemory I { get; private set; }

        [SerializeField] Volume volume;
        [SerializeField] Light sun;

        const int Landmarks = 7;
        /// <summary>Height of the sun in degrees.</summary>
        public const float Noon = 26, Dusk = 9;
        static readonly Color Haze = Palette.Hex("A6AAB4"), CaveAir = Palette.Hex("1B1C2A"), Smoke = Palette.Hex("8F7C90"), RedSun = Palette.Hex("FFB27A"), Overcast = Palette.Hex("8D97A3");
        static readonly Color CaveGlow = Palette.Hex("5A5C78");
        static readonly int Air = Shader.PropertyToID("_Udara"), Veil = Shader.PropertyToID("_Hawa");
        Color sky, horizon, ground;
        float memory, fire;

        public void Bind(Volume v, Light l)
        {
            volume = v;
            sun = l;
        }

        void Awake()
        {
            I = this;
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
            var look = Rona.Lerp(Rona.Lerp(Rona.Lerp(Rona.Lupa, Rona.Ingat, memory), Rona.Senja, fire), Rona.Mendung, gloom);
            Rona.Lerp(look, Rona.Guha, dark).Apply(volume.profile);

            var veiled = Color.Lerp(Color.Lerp(Haze, Smoke, fire), Overcast * (1 - 0.45f * weather.Storm), gloom) + Color.white * (flash * 0.25f);
            Vector4 air = Color.Lerp(veiled, CaveAir, dark).linear;
            air.w = Mathf.Max(dark, 0.92f * gloom, Mathf.Lerp(0.3f * (1 - memory), 0.12f, fire));
            Shader.SetGlobalVector(Veil, air);
            float thick = Mathf.Lerp(0.0007f * (1 - memory), 0.0004f, fire) + 0.0085f * weather.Mist + 0.0022f * weather.Rain;
            // Ground mist, shafts of sunlight, clear air and fog.
            Shader.SetGlobalVector(Air, new Vector4(
                (Mathf.Lerp(0.005f, 0.0025f, memory) + 0.03f * weather.Mist) * (1 - dark),
                Mathf.Lerp(0.09f, 0.11f, memory) * (1 - 0.8f * gloom) * (1 - dark),
                Mathf.Lerp(0.0007f, 0.0009f, fire) * (1 - dark),
                Mathf.Lerp(thick, 0.011f, dark)));

            // Towards the evening of the siege the sun nearly touches the hills, and the sky reddens by itself.
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(Noon, Dusk, fire), sun.transform.eulerAngles.y, 0);
            sun.color = Color.Lerp(Color.Lerp(Color.Lerp(new Color(1, 0.9f, 0.8f), Palette.SunWarm, memory), RedSun, fire), Overcast, gloom * 0.8f);
            sun.intensity = (Mathf.Lerp(2.7f, 3.2f, memory) * (1 - 0.78f * gloom) + flash * 2.5f) * (1 - dark);
            // Clouds scatter the light, so shadows soften.
            sun.shadowStrength = Mathf.Lerp(0.97f, 0.62f, gloom);
            var veil = Color.Lerp(Color.white, new Color(0.8f, 0.88f, 1), gloom) * (1 + 0.45f * gloom - 0.15f * weather.Storm + flash);
            RenderSettings.ambientSkyColor = Color.Lerp(sky * veil, CaveGlow, dark);
            RenderSettings.ambientEquatorColor = Color.Lerp(horizon * veil, CaveGlow, dark);
            RenderSettings.ambientGroundColor = Color.Lerp(ground * veil, CaveGlow, dark);
            RenderSettings.reflectionIntensity = 1 - 0.9f * dark;
        }
    }
}
