using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Akik
{
    public enum Langit { Cerah, Kabut, Hujan, Badai }

    /// <summary>
    /// The weather. Mist shortens every eye, rain drowns footsteps and wakes the fish, wind pushes arrows and flyers,
    /// and a storm throws lightning at marked places. In the story it changes by itself; the sky mode chooses it.
    /// </summary>
    public class Cuaca : MonoBehaviour
    {
        static readonly int Overcast = Shader.PropertyToID("_Mendung"), Wet = Shader.PropertyToID("_Basah"), Gust = Shader.PropertyToID("_Embus"), Glow = Shader.PropertyToID("_Kilat");
        const float StrikeRadius = 5;

        public static Cuaca I { get; private set; }

        public Langit Now { get; private set; }
        /// <summary>Each 0 to 1, easing towards the weather of the moment.</summary>
        public float Rain { get; private set; }
        public float Mist { get; private set; }
        public float Storm { get; private set; }
        /// <summary>Light of a lightning bolt in the clouds, gone in a blink.</summary>
        public float Flash { get; private set; }
        /// <summary>Metres per second.</summary>
        public Vector3 Wind { get; private set; }
        public float Gloom => Mathf.Clamp01(0.55f * Rain + 0.3f * Storm + 0.6f * Mist);

        /// <summary>How far enemies see and hear, against a clear day.</summary>
        public float Sight => 1 - 0.45f * Mist - 0.2f * Rain;
        public float Hearing => 1 - 0.45f * Rain - 0.15f * Storm;

        public static Text2 Name(Langit kind) => kind switch
        {
            Langit.Kabut => new("Kabut", "Mist"),
            Langit.Hujan => new("Hujan", "Rain"),
            Langit.Badai => new("Badai petir", "Thunderstorm"),
            _ => new("Cerah", "Clear"),
        };

        static Text2 News(Langit kind) => kind switch
        {
            Langit.Kabut => new("Kabut turun. Pandangan musuh memendek", "Mist settles. Enemies see less far"),
            Langit.Hujan => new("Hujan turun. Langkahmu sulit didengar", "Rain falls. Your steps are hard to hear"),
            Langit.Badai => new("Badai datang. Jauhi lingkaran petir", "A storm breaks. Keep out of the lightning rings"),
            _ => new("Langit kembali cerah", "The sky clears"),
        };

        ParticleSystem drops;
        UniversalAdditionalLightData sun;
        float changeAt, wet, heading, nextBolt;
        Vector2 drift;
        Vector3 eye;

        void Awake()
        {
            I = this;
            changeAt = Random.Range(120f, 200f);
        }

        void Start()
        {
            sun = RenderSettings.sun.GetUniversalAdditionalLightData();
            drops = Drops();
        }

        /// <summary>Calls up a weather. It holds until the next call when the sky mode is on.</summary>
        public void Set(Langit kind, bool atOnce = false)
        {
            if (kind != Now) Hud.I.Float(News(kind), Palette.Kalimaya);
            Now = kind;
            changeAt = Time.time + (kind == Langit.Cerah ? Random.Range(140f, 230f) : Random.Range(70f, 120f));
            nextBolt = Time.time + 4;
            if (atOnce) Ease(1);
        }

        void Update()
        {
            if (!GameManager.Playing) return;
            if (!Siege.On && Time.time > changeAt) Set(Now != Langit.Cerah ? Langit.Cerah : (Langit)Random.Range(1, 4));
            Ease(1 - Mathf.Exp(-0.35f * Time.deltaTime));
            if (Now == Langit.Badai && Storm > 0.6f && Time.time > nextBolt && Cave.Dark < 0.3f)
            {
                nextBolt = Time.time + Random.Range(4.5f, 8);
                var around = Random.insideUnitCircle * (Siege.On ? 22 : 26);
                var at = PlayerController.I.transform.position + new Vector3(around.x, 0, around.y) + (Siege.On ? Flight.I.Velocity : Vector3.zero);
                Strike(at, 1.5f);
            }
        }

        void Ease(float share)
        {
            Rain = Mathf.Lerp(Rain, Now switch { Langit.Hujan => 0.75f, Langit.Badai => 1, _ => 0 }, share);
            Mist = Mathf.Lerp(Mist, Now switch { Langit.Kabut => 1, Langit.Hujan => 0.2f, _ => 0 }, share);
            Storm = Mathf.Lerp(Storm, Now == Langit.Badai ? 1 : 0, share);
            // Wet things dry far more slowly than they soak.
            wet = Mathf.MoveTowards(wet, Mathf.Max(Rain, Mist * 0.35f), share * (Rain > wet ? 0.6f : 0.12f));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime, gust = 0.65f + 0.7f * Mathf.PerlinNoise(Time.time * 0.22f, 3);
            heading += (Mathf.PerlinNoise(Time.time * 0.03f, 9) - 0.5f) * 14 * dt;
            Wind = Quaternion.Euler(0, 60 + heading, 0) * Vector3.forward * ((2 + 4 * Rain + 9 * Storm - 1.2f * Mist) * gust);
            Flash = Mathf.MoveTowards(Flash, 0, 5 * dt);

            Shader.SetGlobalFloat(Overcast, Gloom);
            Shader.SetGlobalFloat(Wet, wet * (1 - Cave.Dark));
            Shader.SetGlobalFloat(Gust, 0.75f + Wind.magnitude * 0.13f);
            Shader.SetGlobalFloat(Glow, Flash);
            drift += new Vector2(Wind.x, Wind.z) * (1.6f * dt);
            sun.lightCookieOffset = drift;

            var cam = Camera.main.transform;
            var pace = dt > 0 ? Vector3.ClampMagnitude((cam.position - eye) / dt, 50) : Vector3.zero;
            eye = cam.position;
            bool roofed = Cave.Dark > 0.2f || Physics.Raycast(eye, Vector3.up, 14, Layers.World);
            var emission = drops.emission;
            emission.rateOverTime = roofed ? 0 : 1700 * Rain;
            // Ahead of a fast camera, and upwind of it.
            drops.transform.position = eye + Vector3.up * 11 + pace * 0.45f - Wind * 0.4f;
            var fall = drops.velocityOverLifetime;
            fall.x = Wind.x;
            fall.z = Wind.z;
            if (roofed) return;
            for (int i = 0; i < 5; i++)
            {
                if (Random.value > Rain) continue;
                var from = eye + cam.forward * 7 + new Vector3(Random.Range(-9f, 9f), 6, Random.Range(-9f, 9f));
                if (Physics.Raycast(from, Vector3.down, out var hit, 14, Layers.World)) Vfx.Mote(hit.point + Vector3.up * 0.04f, Vector3.up * 0.8f, Palette.Cream.Alpha(0.22f), 0.09f, 0.13f);
            }
        }

        /// <summary>Marks a place, then lightning hits it: foes, and Petruk too. A raised shield drinks the bolt.</summary>
        public void Strike(Vector3 at, float warning)
        {
            StartCoroutine(Fall());

            IEnumerator Fall()
            {
                var ground = Siege.Ground(at);
                // Over the sea and high above the hills the bolt aims at the height of the flyer.
                var mark = Siege.On ? new Vector3(at.x, PlayerController.I.transform.position.y, at.z) : ground;
                Vfx.Danger(ground, StrikeRadius, warning);
                for (float t = 0; t < warning; t += Time.deltaTime)
                {
                    if (Siege.On)
                        for (int i = 0; i < 2; i++)
                        {
                            float a = Random.value * 2 * Mathf.PI;
                            Vfx.Mote(mark + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * StrikeRadius, Vector3.up * 2, Palette.Kalimaya, 0.35f, 0.35f);
                        }
                    yield return null;
                }
                Flash = 1;
                Vfx.Lightning(ground + new Vector3(Random.Range(-14f, 14f), 90, Random.Range(-14f, 14f)), ground, Palette.Kalimaya);
                Vfx.Slam(ground, Palette.Kalimaya, 4);
                CameraRig.I.Shake(0.5f);
                Hurt(mark, ground);
                yield return new WaitForSeconds(Mathf.Min(1.5f, Vector3.Distance(eye, ground) / 340));
                Audio.Play(Sfx.Heavy, 0.9f, 0.3f);
            }
        }

        static void Hurt(Vector3 mark, Vector3 ground)
        {
            foreach (var foe in EnemyDirector.I.Foes.ToArray())
                if (Aside(foe.Core, mark) < StrikeRadius + foe.Girth) foe.Strike(140, true);
            var raka = PlayerController.I;
            if (Aside(raka.transform.position, mark) > StrikeRadius || !Siege.On && raka.transform.position.y > ground.y + 6) return;
            if (Flight.Shielded)
            {
                PlayerStats.I.AddEnergy(45);
                Audio.Play(Sfx.Parry);
                Hud.I.Float(Loc.T("Perisai menyerap petir", "The shield drinks the lightning"), Palette.Hijau);
            }
            else if (!raka.Invulnerable) PlayerStats.I.Hurt(18);
        }

        static float Aside(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        ParticleSystem Drops()
        {
            var go = new GameObject("Hujan");
            go.transform.SetParent(transform);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop();
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0;
            main.startLifetime = 0.75f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.045f);
            main.startColor = new Color(0.75f, 0.82f, 0.95f, 0.2f);
            main.maxParticles = 1600;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26, 3, 26);
            var fall = system.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = fall.z = 0;
            fall.y = -24;
            var draw = system.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = GameAssets.I.glow;
            draw.renderMode = ParticleSystemRenderMode.Stretch;
            draw.velocityScale = 0.05f;
            draw.lengthScale = 1;
            system.Play();
            return system;
        }
    }
}
