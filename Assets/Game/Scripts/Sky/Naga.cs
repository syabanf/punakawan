using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// The serpent of the southern sea. Its body follows the path the head has flown. It dives and breaches, breathes a beam
    /// that chases Petruk, rushes through him, and below half of its strength calls lightning down.
    /// </summary>
    public class Naga : Penerbang
    {
        const int Rings = 30;
        const float Thick = 4.4f, Step = 0.8f, Swim = 22, BreathReach = 85;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public override string Title => Loc.T("NAGA SEGARA KIDUL", "SERPENT OF THE SOUTHERN SEA");

        Transform head;
        readonly Transform[] rings = new Transform[Rings];
        readonly float[] sizes = new float[Rings], along = new float[Rings];
        /// <summary>Places the head has been, newest first.</summary>
        readonly List<Vector3> path = new();
        Renderer[] skins;
        MaterialPropertyBlock lit;
        Shaft breath;
        Vector3 centre;
        float nextTouch, side = 1;
        bool above, bright;

        public static Naga Spawn(Vector3 centre)
        {
            var naga = new GameObject("Naga Segara Kidul").AddComponent<Naga>();
            naga.centre = centre;
            naga.transform.position = centre + new Vector3(0, -30, 90);
            naga.Grow();
            return naga;
        }

        protected override void Awake()
        {
            base.Awake();
            full = health = 5200;
            Girth = 3.4f;
        }

        void Grow()
        {
            lit = new MaterialPropertyBlock();
            head = Instantiate(GameAssets.Prefab("NagaKepala"), transform).transform;
            head.localScale = Vector3.one * (Thick * 1.55f);
            float at = Thick * 0.75f;
            for (int i = 0; i < Rings; i++)
            {
                float t = i / (Rings - 1f);
                sizes[i] = Thick * Mathf.Lerp(0.72f, 1, Mathf.SmoothStep(0, 1, t * 5)) * Mathf.Lerp(1, 0.16f, Mathf.SmoothStep(0, 1, (t - 0.45f) / 0.55f));
                along[i] = at += sizes[i] * 0.46f;
                at += sizes[i] * 0.46f;
                rings[i] = Instantiate(GameAssets.Prefab("NagaRuas"), transform).transform;
            }
            for (float d = 0; d < at + 10; d += Step) path.Add(transform.position + Vector3.down * d * 0.5f + Vector3.forward * d);
            skins = GetComponentsInChildren<Renderer>();
            breath = Shaft.Make("Napas", null, Palette.Kalimaya, 2.6f, true);
        }

        void Start() => StartCoroutine(Live());

        protected override void OnDisable()
        {
            base.OnDisable();
            if (breath) Destroy(breath.gameObject);
        }

        protected override void Update()
        {
            base.Update();
            if (bright != Flashing)
            {
                bright = Flashing;
                lit.SetColor(BaseColor, Color.white * 1.5f);
                foreach (var skin in skins) skin.SetPropertyBlock(bright ? lit : null);
            }
            Follow();
        }

        protected override void Fly()
        {
            transform.position += velocity * Time.deltaTime;
            var way = velocity.sqrMagnitude > 4 ? velocity : Player - transform.position;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), 6 * Time.deltaTime);
            if (above != transform.position.y > Siege.Sea)
            {
                above = !above;
                Breach(1);
            }
            Touch();
        }

        void Breach(float force)
        {
            var at = new Vector3(transform.position.x, Siege.Sea, transform.position.z);
            for (int i = 0; i < 9; i++) Vfx.Splash(at + Quaternion.Euler(0, i * 40, 0) * Vector3.forward * 3.2f, 5 * force);
            Vfx.Dust(at, 9 * force, 16);
            Audio.Play(Sfx.Splash, force);
            if (Vector3.Distance(at, Player) < 60) CameraRig.I.Shake(0.6f * force);
        }

        /// <summary>Strings the body along the path of the head.</summary>
        void Follow()
        {
            head.SetPositionAndRotation(transform.position, transform.rotation);
            while (Vector3.Distance(path[0], transform.position) > Step)
            {
                path.Insert(0, Vector3.MoveTowards(path[0], transform.position, Step));
                path.RemoveAt(path.Count - 1);
            }
            float lead = Vector3.Distance(path[0], transform.position);
            for (int i = 0; i < Rings; i++)
            {
                Vector3 front = At(along[i] - lead - sizes[i] * 0.4f), back = At(along[i] - lead + sizes[i] * 0.4f);
                float swell = 1 + 0.03f * Mathf.Sin(Time.time * 2 - i * 0.5f);
                rings[i].SetPositionAndRotation((front + back) / 2, Quaternion.LookRotation(front - back));
                rings[i].localScale = new Vector3(sizes[i] * swell, sizes[i] * swell, sizes[i]);
            }
        }

        Vector3 At(float distance)
        {
            float i = Mathf.Max(0, distance) / Step;
            int k = Mathf.Min((int)i, path.Count - 2);
            return Vector3.LerpUnclamped(path[k], path[k + 1], i - k);
        }

        /// <summary>Coils that brush against Petruk throw him aside.</summary>
        void Touch()
        {
            if (Time.time < nextTouch) return;
            for (int i = 0; i < Rings; i += 2)
            {
                if (Vector3.Distance(rings[i].position, Player) > sizes[i] * 0.5f + 0.7f) continue;
                nextTouch = Time.time + 1.2f;
                Ram(8, 40, 0);
                return;
            }
        }

        IEnumerator Live()
        {
            // Out of the water in a tall arc before the fight begins.
            yield return Rise();
            while (true)
            {
                yield return Circle(Random.Range(2.5f, 4.5f));
                float dice = Random.value;
                if (dice < 0.4f) yield return Breathe(Share < 0.5f ? 3.4f : 2.4f);
                else if (dice < 0.75f) yield return Rush();
                else yield return Share < 0.5f ? Call() : Spit();
            }
        }

        IEnumerator Rise()
        {
            Audio.Play(Sfx.Alert);
            for (float t = 0; t < 3; t += Time.deltaTime)
            {
                Steer(centre + new Vector3(0, 46, 40), 30, 2);
                yield return null;
            }
        }

        /// <summary>Swims around the arena, over and under the surface, and snakes as it goes.</summary>
        IEnumerator Circle(float seconds)
        {
            if (Random.value < 0.3f) side = -side;
            for (float t = 0; t < seconds || Stunned; t += Time.deltaTime)
            {
                if (Stunned)
                {
                    velocity = Vector3.Lerp(velocity, Vector3.down * 2, 3 * Time.deltaTime);
                    yield return null;
                    continue;
                }
                var away = transform.position - Player;
                away.y = 0;
                var goal = Player + Quaternion.Euler(0, side * 50, 0) * away.normalized * 40;
                goal.y = Siege.Sea + 10 + 17 * Mathf.Sin(Time.time * 0.9f);
                Wind(goal, Share < 0.5f ? Swim * 1.3f : Swim);
                yield return null;
            }
        }

        void Wind(Vector3 goal, float pace, float grip = 1.7f)
        {
            var way = (goal - transform.position).normalized;
            way += Vector3.Cross(Vector3.up, way) * (Mathf.Sin(Time.time * 2.3f) * 0.55f);
            velocity = Vector3.Lerp(velocity, way.normalized * pace, 1 - Mathf.Exp(-grip * Time.deltaTime));
        }

        Vector3 Mouth => transform.position + transform.forward * (Thick * 0.85f);

        /// <summary>Hangs over the water with open jaws; the beam turns after Petruk, slower than he can fly.</summary>
        IEnumerator Breathe(float seconds)
        {
            Audio.Play(Sfx.Power, 0.8f);
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                Hover();
                for (int i = 0; i < 2; i++)
                {
                    var from = Random.onUnitSphere * 5;
                    Vfx.Mote(Mouth + from, -from * 2.4f, Palette.Kalimaya, 0.3f, 0.4f);
                }
                yield return null;
            }
            var aim = Player - Flight.I.Velocity * 0.4f;
            float tick = 0;
            for (float t = 0; t < seconds && !Stunned; t += Time.deltaTime)
            {
                Hover();
                aim = Vector3.MoveTowards(aim, Player, (Share < 0.5f ? 17 : 12.5f) * Time.deltaTime);
                var way = (aim - Mouth).normalized;
                var end = Mouth + way * BreathReach;
                breath.Width = 2.6f + 0.5f * Mathf.Sin(Time.time * 40);
                breath.Show(Mouth, end);
                Vfx.Flash(Mouth + way * 6, Palette.Kalimaya, 7);
                float sea = (Siege.Sea - Mouth.y) / way.y;
                if (way.y < 0 && sea < BreathReach) Vfx.Splash(Mouth + way * sea, 3);
                if (Time.time > tick && Vector3.Cross(way, Player - Mouth).magnitude < 1.9f && Vector3.Dot(way, Player - Mouth) > 0)
                {
                    tick = Time.time + 0.25f;
                    if (Flight.Shielded) PlayerStats.I.AddEnergy(6);
                    else if (!PlayerController.I.Invulnerable) PlayerStats.I.Hurt(6);
                }
                yield return null;
            }
            breath.Hide();
        }

        void Hover()
        {
            var goal = transform.position;
            goal.y = Siege.Sea + 16;
            velocity = Vector3.Lerp(velocity, (goal - transform.position) * 0.8f, 3 * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Player - transform.position), 4 * Time.deltaTime);
        }

        /// <summary>Red eyes, then straight through the place where Petruk is heading.</summary>
        IEnumerator Rush()
        {
            Audio.Play(Sfx.Alert);
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                Hover();
                if (Random.value < 0.5f) Vfx.Glint(head.position + transform.forward * 2 + transform.up * 1.5f, Palette.Red);
                yield return null;
            }
            var way = Player + Flight.I.Velocity * 0.4f - transform.position;
            bool struck = false;
            for (float t = 0; t < (way.magnitude + 34) / 44; t += Time.deltaTime)
            {
                velocity = Vector3.Lerp(velocity, way.normalized * 44, 8 * Time.deltaTime);
                if (!struck && Vector3.Distance(Mouth, Player) < Girth + 1)
                {
                    struck = true;
                    Ram(24, 220, 3.2f);
                    if (Stunned) yield break;
                }
                yield return null;
            }
        }

        IEnumerator Spit()
        {
            for (int i = 0; i < 3; i++)
            {
                for (float t = 0; t < 0.45f; t += Time.deltaTime)
                {
                    Hover();
                    yield return null;
                }
                var way = Player + Flight.I.Velocity * 0.6f - Mouth;
                for (int k = -2; k <= 2; k++) Projectile.Launch(Mouth, Quaternion.Euler(0, k * 8, 0) * way.normalized * 29, Palette.Kalimaya, 9, false);
                Audio.Play(Sfx.Power, 0.5f);
            }
        }

        IEnumerator Call()
        {
            Audio.Play(Sfx.Alert);
            Vfx.Burst(transform.position, Palette.Kalimaya, 60, 18, 0.4f, 0.9f, 0);
            for (int i = 0; i < 5; i++)
            {
                Cuaca.I.Strike(Player + Flight.I.Velocity * 1.1f, 1.2f);
                yield return Circle(0.6f);
            }
        }

        protected override IEnumerator Fall()
        {
            breath.Hide();
            Audio.Play(Sfx.Kill);
            for (float t = 0; t < 5; t += Time.deltaTime)
            {
                // One last climb, then the weight of it all comes down.
                velocity = t < 1.4f ? Vector3.Lerp(velocity, Vector3.up * 20 + transform.right * 6, 3 * Time.deltaTime) : velocity + Vector3.down * (26 * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(velocity), 4 * Time.deltaTime);
                var at = rings[Random.Range(0, Rings)].position;
                if (Random.value < 14 * Time.deltaTime) Vfx.Burst(at, Palette.Kalimaya, 24, 12, 0.3f, 0.7f, 0);
                Vfx.Mote(at, Vector3.up * 4, Palette.Gold, 0.9f, 0.9f);
                if (above && transform.position.y < Siege.Sea)
                {
                    above = false;
                    Breach(2);
                    CameraRig.I.Shake(2);
                }
                if (transform.position.y < Siege.Sea - 45) break;
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
