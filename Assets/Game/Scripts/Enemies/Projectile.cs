using UnityEngine;

namespace Akik
{
    /// <summary>A glowing bolt. The player's stones curve toward enemies; fog bolts fly straight and can be parried.</summary>
    public class Projectile : MonoBehaviour
    {
        Vector3 velocity;
        Color color;
        float damage, age, pace;
        bool friendly;

        public static void Launch(Vector3 at, Vector3 velocity, Color color, float damage, bool friendly)
        {
            var go = Instantiate(GameAssets.Prefab("Bolt"), at, Quaternion.identity);
            var p = go.AddComponent<Projectile>();
            p.velocity = velocity;
            p.pace = Mathf.Max(17, velocity.magnitude);
            p.color = color;
            p.damage = damage;
            p.friendly = friendly;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color * 2.2f);
            go.GetComponentInChildren<MeshRenderer>().SetPropertyBlock(block);
            var trail = go.GetComponent<TrailRenderer>();
            trail.startColor = color;
            trail.endColor = color.Alpha(0);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (friendly) Home();
            var step = velocity * Time.deltaTime;
            if (age > 4 || Physics.Raycast(transform.position, step, out _, step.magnitude + 0.1f, Layers.World))
            {
                Pop();
                return;
            }
            transform.position += step;
            Vfx.Mote(transform.position, velocity, color, Random.Range(0.75f, 1.05f), 0.04f);
            if (friendly) HitEnemies();
            else HitPlayer();
        }

        void Home()
        {
            if (age < 0.3f) return;
            IFoe target = null;
            float best = Siege.On ? 60 : 18;
            if (Siege.On && Kunci.I.Target is { } held) target = held;
            else foreach (var e in EnemyDirector.I.Foes)
            {
                float d = Vector3.Distance(e.Core, transform.position);
                if (d >= best) continue;
                best = d;
                target = e;
            }
            if (target == null) return;
            var to = (target.Core - transform.position).normalized;
            velocity = Vector3.RotateTowards(velocity, to * pace, 9 * Time.deltaTime, 40 * Time.deltaTime);
        }

        void HitEnemies()
        {
            foreach (var e in EnemyDirector.I.Foes)
            {
                if (Vector3.Distance(e.Core, transform.position) > e.Girth + 0.75f) continue;
                e.Strike(damage, true);
                Audio.Play(Sfx.Hit);
                Pop();
                return;
            }
        }

        void HitPlayer()
        {
            var player = PlayerController.I;
            if (Vector3.Distance(player.transform.position + Vector3.up * (player.Crouching ? 0.7f : 1.1f), transform.position) > 0.75f) return;
            if (Flight.Shielded || player.GetComponent<PlayerCombat>().TryDeflect(null))
            {
                friendly = true;
                damage *= 2.5f;
                age = 0.3f;
                velocity = -velocity;
                return;
            }
            if (player.DodgeFresh)
            {
                player.GetComponent<PlayerCombat>().DodgedPerfectly();
                age = 9;
            }
            if (player.Invulnerable) return;
            PlayerStats.I.Hurt(damage);
            CameraRig.I.Shake(0.3f);
            Pop();
        }

        void Pop()
        {
            Vfx.Burst(transform.position, color, 16, 4, 0.16f, 0.4f, 0);
            Destroy(gameObject);
        }
    }
}
