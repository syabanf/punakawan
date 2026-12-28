using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>A flying fox the fog has taken. It circles the player, spits fog and swoops. The king is the same animal, many times larger.</summary>
    public class Kalong : Penerbang
    {
        public bool King { get; private set; }
        public override string Title => King ? Loc.T("RAJA KALONG", "THE BAT KING") : null;

        Animator animator;
        float speed, damage, side;
        string clip = "";

        public static Kalong Spawn(Vector3 at, bool king)
        {
            var bat = Instantiate(GameAssets.Prefab("Kalong"), at, Quaternion.identity).GetComponent<Kalong>();
            bat.King = king;
            bat.full = bat.health = king ? 4200 : 70;
            bat.speed = king ? 17 : Random.Range(13f, 18f);
            bat.damage = king ? 20 : 9;
            if (king) bat.Crown();
            bat.Girth = king ? 3.2f : 0.9f;
            // The model measures a metre and a half from wing to wing.
            bat.transform.localScale *= king ? 5 : Random.Range(0.9f, 1.25f);
            Vfx.Fog(at, Palette.Kabut, king ? 60 : 20);
            return bat;
        }

        protected override void Awake()
        {
            base.Awake();
            animator = GetComponentInChildren<Animator>();
            side = Random.value < 0.5f ? -1 : 1;
        }

        void Start() => StartCoroutine(Live());

        /// <summary>The king drags fog behind his wings and looks out of burning eyes.</summary>
        void Crown()
        {
            foreach (float x in new[] { -0.62f, 0.62f }) Vfx.Trail(transform, new Vector3(x, 0, -0.1f), Palette.Kabut.Alpha(0.55f), 0.8f, 0.9f);
        }

        protected override void Fly()
        {
            transform.position += velocity * Time.deltaTime;
            var look = velocity.sqrMagnitude > 9 ? velocity : Player - transform.position;
            var turn = Quaternion.LookRotation(look);
            float roll = Mathf.Clamp(Vector3.SignedAngle(transform.forward, look, Vector3.up), -40, 40);
            transform.rotation = Quaternion.Slerp(transform.rotation, turn * Quaternion.Euler(0, 0, -roll), 5 * Time.deltaTime);
            if (Random.value < (King ? 16 : 5) * Time.deltaTime)
                Vfx.Mote(transform.position + Random.insideUnitSphere * Girth, velocity * 0.2f, Palette.Kabut, King ? 0.9f : 0.3f, 0.9f);
        }

        void Show(string next, float rate = 1)
        {
            animator.speed = King ? rate * 0.55f : rate;
            if (next == clip) return;
            clip = next;
            animator.CrossFadeInFixedTime(next, 0.2f);
        }

        IEnumerator Live()
        {
            while (!dead)
            {
                yield return Circle(King ? Random.Range(1.6f, 2.8f) : Random.Range(1.8f, 4.5f));
                if (!King && !Siege.I.MayAttack()) continue;
                if (King) yield return Reign();
                else if (Random.value < 0.4f) yield return Swoop(1);
                else yield return Spit(1);
            }
        }

        IEnumerator Circle(float seconds)
        {
            float ring = King ? 26 : Random.Range(13f, 22f), high = King ? 7 : Random.Range(-2f, 8f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (Stunned) velocity = Vector3.Lerp(velocity, Vector3.down * 3, 4 * Time.deltaTime);
                else
                {
                    var away = transform.position - Player;
                    away.y = 0;
                    Steer(Player + Quaternion.Euler(0, side * 35, 0) * away.normalized * ring + Vector3.up * high, speed);
                    Show(velocity.y < -4 ? "Luncur" : "Terbang", 1.3f);
                }
                yield return null;
            }
            if (Random.value < 0.3f) side = -side;
        }

        IEnumerator Reign()
        {
            bool angry = Share < 0.5f;
            float dice = Random.value;
            if (dice < 0.3f) yield return Swoop(angry ? 3 : 2);
            else if (dice < 0.75f) yield return Spit(angry ? 5 : 3);
            else
            {
                Audio.Play(Sfx.Alert);
                Vfx.Burst(transform.position, Palette.Kabut, 60, 16, 0.5f, 0.9f, 0);
                CameraRig.I.Shake(0.6f);
                Siege.I.Call(angry ? 4 : 3);
                yield return Circle(1.5f);
            }
        }

        /// <summary>Hangs in the air, gathers fog and spits it where the player will be.</summary>
        IEnumerator Spit(int rounds)
        {
            Vfx.Glint(transform.position + transform.forward * Girth, Palette.Kabut);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                velocity = Vector3.Lerp(velocity, Vector3.zero, 5 * Time.deltaTime);
                Show("Diam", 1.4f);
                yield return null;
            }
            for (int i = 0; i < rounds && !dead; i++)
            {
                const float pace = 27;
                var from = transform.position + transform.forward * Girth;
                float flight = Vector3.Distance(Player, from) / pace;
                var way = Player + Flight.I.Velocity * (flight * 0.75f) - from;
                int wide = King ? 3 : 0;
                for (int k = -wide; k <= wide; k++)
                    Projectile.Launch(from, Quaternion.Euler(0, k * 9, 0) * way.normalized * pace, Palette.Kabut, damage, false);
                Audio.Play(Sfx.Power, 0.3f);
                yield return new WaitForSeconds(0.45f);
            }
        }

        /// <summary>Shrieks, then rushes through the place where the player is.</summary>
        IEnumerator Swoop(int passes)
        {
            for (int i = 0; i < passes && !dead; i++)
            {
                Vfx.Glint(transform.position + transform.forward * Girth, Palette.Red);
                Audio.Play(Sfx.Alert, King ? 1 : 0.4f);
                float windup = King ? 0.8f : 0.6f;
                for (float t = 0; t < windup; t += Time.deltaTime)
                {
                    velocity = Vector3.Lerp(velocity, (transform.position - Player).normalized * 4 + Vector3.up * 3, 5 * Time.deltaTime);
                    Show("Diam", 2);
                    yield return null;
                }
                var way = Player + Flight.I.Velocity * 0.35f - transform.position;
                float pace = King ? 40 : 30;
                bool struck = false;
                Show("Luncur", 1);
                for (float t = 0; t < (way.magnitude + 10) / pace && !dead; t += Time.deltaTime)
                {
                    velocity = way.normalized * pace;
                    if (Physics.SphereCast(transform.position, Girth * 0.5f, velocity.normalized, out _, 3 + Girth, Layers.World)) break;
                    if (!struck && Vector3.Distance(Player, transform.position) < Girth + 0.9f)
                    {
                        struck = true;
                        Ram(damage * 1.4f, King ? 160 : 90, 1);
                    }
                    yield return null;
                }
                velocity = Vector3.up * 8;
            }
        }

        protected override void Shoved()
        {
            if (!King) velocity = (transform.position - Player).normalized * 14;
        }

        protected override IEnumerator Fall()
        {
            Audio.Play(Sfx.Kill, King ? 1 : 0.6f);
            Vfx.Burst(transform.position, Palette.Kabut, King ? 90 : 26, King ? 18 : 8, King ? 0.5f : 0.2f, 0.8f, 0);
            Vfx.Fog(transform.position, Palette.Fog, King ? 50 : 16);
            Show("Luncur", 0.3f);
            var spin = Random.onUnitSphere * (King ? 60 : 260);
            for (float t = 0; t < 6; t += Time.deltaTime)
            {
                velocity += Vector3.down * (22 * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
                transform.Rotate(spin * Time.deltaTime, Space.World);
                if (King) Vfx.Mote(transform.position + Random.insideUnitSphere * 2, Vector3.up * 2, Palette.Gold, 0.7f, 0.8f);
                if (transform.position.y < Siege.Ground(transform.position).y + 0.5f) break;
                yield return null;
            }
            if (King)
            {
                CameraRig.I.Shake(1.5f);
                Audio.Play(Sfx.Heavy);
                Vfx.Slam(transform.position, Palette.Kabut, 14);
            }
            else Vfx.Dust(transform.position, 2, 5);
            Vfx.Fog(transform.position, Palette.Kabut, King ? 60 : 14);
            Destroy(gameObject);
        }
    }
}
