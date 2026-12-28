using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// A warrior the fog has raised, in the dress of the wayang. It flies as Petruk does: it circles, throws fog,
    /// and closes in for a chain of blows that a shield can break. The red ones lead: they strike more often and last longer.
    /// </summary>
    public class Kesatria : Penerbang
    {
        static readonly int Gone = Shader.PropertyToID("_Gone");
        /// <summary>The chain: clip, frame of contact, last frame.</summary>
        static readonly (string clip, float contact, float end)[] Blows = { ("Jotos", 8, 22), ("Tumit", 9, 24), ("Godam", 11, 26) };

        [SerializeField] bool elite;

        public override Vector3 Core => transform.position + Vector3.up;

        CharacterAnim anim;
        Luwes supple;
        float side, tilt, bank, poseUntil;

        public void Lead() => elite = true;

        public static Kesatria Spawn(Vector3 at, bool elite)
        {
            Vfx.Fog(at + Vector3.up, Palette.Kabut, 26);
            Vfx.Burst(at + Vector3.up, elite ? Palette.Merah : Palette.Kabut, 30, 9, 0.2f, 0.6f, 0);
            return Instantiate(GameAssets.Prefab(elite ? "KesatriaBeureum" : "KesatriaHideung"), at, Quaternion.identity).GetComponent<Kesatria>();
        }

        protected override void Awake()
        {
            base.Awake();
            anim = GetComponent<CharacterAnim>();
            supple = GetComponent<Luwes>();
            full = health = elite ? 420 : 210;
            Girth = 0.9f;
            side = Random.value < 0.5f ? -1 : 1;
        }

        void Start() => StartCoroutine(Live());

        protected override void Fly()
        {
            transform.position += velocity * Time.deltaTime;
            float dt = Time.deltaTime, speed = velocity.magnitude;
            bool acting = Time.time < poseUntil;
            var look = acting || speed < 7 ? Player - Core : velocity;
            look.y = 0;
            float turned = Vector3.SignedAngle(transform.forward, look, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 7 * dt);
            float level = speed < 1 ? 0 : 90 - Mathf.Asin(velocity.y / speed) * Mathf.Rad2Deg;
            tilt = Mathf.Lerp(tilt, acting ? 14 : level * Mathf.InverseLerp(4, 26, speed) * 0.9f, 6 * dt);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-turned * 1.4f - Vector3.Dot(velocity, transform.right) * 1.2f, -55, 55), 5 * dt);
            anim.Lean(tilt, bank, 1);
            if (!acting) anim.Play(speed < 5 ? "Layang" : speed < 17 ? "Luncur" : "Terbang", 0.25f, 1.15f);
            if (Random.value < 14 * dt) Vfx.Mote(Core + Random.insideUnitSphere * 0.5f, velocity * 0.15f, elite ? Palette.Merah : Palette.Kabut, 0.22f, 0.7f);
        }

        void Pose(string clip, float seconds, float rate = 1, float fade = 0.08f)
        {
            poseUntil = Time.time + seconds;
            anim.Play(clip, fade, rate, true);
        }

        IEnumerator Live()
        {
            Pose("Mekar", 0.7f);
            yield return new WaitForSeconds(0.7f);
            while (true)
            {
                yield return Circle(elite ? Random.Range(0.8f, 2) : Random.Range(1.6f, 3.6f));
                if (!Siege.I.MayAttack()) continue;
                if (Vector3.Distance(Core, Player) < 32 && Random.value < 0.65f) yield return Rush(elite ? 3 : 2);
                else yield return Throw(elite ? 3 : 1);
            }
        }

        IEnumerator Circle(float seconds)
        {
            float ring = Random.Range(13f, 20f), high = Random.Range(-3f, 7f), pace = Random.Range(15f, 21f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (Stunned) velocity = Vector3.Lerp(velocity, Vector3.down * 2, 4 * Time.deltaTime);
                else
                {
                    var away = Core - Player;
                    away.y = 0;
                    Steer(Player + Quaternion.Euler(0, side * 40, 0) * away.normalized * ring + Vector3.up * high, pace, 2.8f);
                }
                yield return null;
            }
            if (Random.value < 0.35f) side = -side;
        }

        /// <summary>Gathers fog in the hand and hurls it where Petruk will be.</summary>
        IEnumerator Throw(int bolts)
        {
            const float pace = 30;
            for (int i = 0; i < bolts; i++)
            {
                Vfx.Glint(Core + transform.forward * 0.6f, Palette.Kabut);
                Pose("Hempas", 0.7f, 1.1f);
                for (float t = 0; t < 8 / 30f / 1.1f; t += Time.deltaTime)
                {
                    velocity = Vector3.Lerp(velocity, Vector3.zero, 5 * Time.deltaTime);
                    yield return null;
                }
                var from = Core + transform.forward * 0.9f;
                var way = Player + Flight.I.Velocity * (Vector3.Distance(Player, from) / pace * 0.8f) - from;
                Projectile.Launch(from, way.normalized * pace, elite ? Palette.Merah : Palette.Kabut, elite ? 12 : 9, false);
                Audio.Play(Sfx.Power, 0.3f);
                yield return new WaitForSeconds(0.3f);
            }
        }

        /// <summary>Winds up with a red glint, then flies in and strikes blow after blow until one is stopped.</summary>
        IEnumerator Rush(int blows)
        {
            Pose("Fists", 0.55f, 1, 0.15f);
            Vfx.Glint(Core + Vector3.up * 0.5f, Palette.Red);
            Audio.Play(Sfx.Alert, 0.4f);
            for (float t = 0; t < 0.55f; t += Time.deltaTime)
            {
                velocity = Vector3.Lerp(velocity, (Core - Player).normalized * 4, 5 * Time.deltaTime);
                yield return null;
            }
            poseUntil = 0;
            for (float t = 0; t < 1.3f && Vector3.Distance(Core, Player) > 2.6f; t += Time.deltaTime)
            {
                velocity = Vector3.Lerp(velocity, (Player - Core).normalized * 38, 9 * Time.deltaTime);
                yield return null;
            }
            for (int i = 0; i < blows && !Stunned && Vector3.Distance(Core, Player) < 6; i++)
            {
                const float rate = 1.05f;
                var (clip, contact, end) = Blows[i];
                Pose(clip, end / 30 / rate, rate);
                for (float t = 0; t < contact / 30 / rate; t += Time.deltaTime)
                {
                    var to = Player - Core;
                    velocity = Vector3.Lerp(velocity, to.normalized * Mathf.Max(0, to.magnitude - 1.3f) * 7, 12 * Time.deltaTime);
                    yield return null;
                }
                if (Vector3.Distance(Core, Player) < 2.7f) Ram(elite ? 13 : 9, elite ? 90 : 70, 1.8f);
                yield return new WaitForSeconds((end - contact) / 30 / rate * 0.6f);
            }
            velocity = (Core - Player).normalized * 12 + Vector3.up * 4;
        }

        protected override void Shoved()
        {
            velocity = (Core - Player).normalized * (elite ? 9 : 15);
            supple.Jolt(velocity, 1.5f);
            if (!elite || Stunned) Pose("Kena", 0.5f, 1.2f, 0.04f);
        }

        /// <summary>Tumbles out of the sky and burns away into fog.</summary>
        protected override IEnumerator Fall()
        {
            Audio.Play(Sfx.Kill, 0.8f);
            Vfx.Burst(Core, elite ? Palette.Merah : Palette.Kabut, 40, 11, 0.25f, 0.8f, 0);
            anim.Play("Kena", 0.05f, 0.7f, true);
            var skins = GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var skin in skins)
                skin.sharedMaterials = System.Array.ConvertAll(skin.sharedMaterials, Enemy.Burning);
            velocity = (Core - Player).normalized * 12 + Vector3.up * 5;
            float spin = Random.Range(180f, 320f) * side;
            yield return Ease.Tween(1.9f, t =>
            {
                velocity += Vector3.down * (20 * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
                anim.Lean(tilt += spin * Time.deltaTime, bank, 1);
                foreach (var skin in skins)
                    foreach (var m in skin.sharedMaterials) m.SetFloat(Gone, t);
                Vfx.Mote(Core + Random.insideUnitSphere * 0.5f, Vector3.up * 2, Palette.Kabut, 0.3f, 0.9f);
            }, x => x, false);
            foreach (var skin in skins)
                foreach (var m in skin.sharedMaterials) Destroy(m);
            Destroy(gameObject);
        }
    }
}
