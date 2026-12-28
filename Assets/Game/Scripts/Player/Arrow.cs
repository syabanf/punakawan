using UnityEngine;

namespace Akik
{
    /// <summary>An arrow in flight. One that misses stays where it lands and can be picked up again.</summary>
    public class Arrow : MonoBehaviour
    {
        public const float Speed = 52, Drop = 9, Length = 0.8f;

        Vector3 velocity, source;
        float damage, age;
        bool stuck;
        const int MostLanded = 24;
        static readonly System.Collections.Generic.Queue<Arrow> landed = new();

        /// <summary>Sends an arrow so that its arc passes through the target point.</summary>
        public static void Shoot(Vector3 from, Vector3 target, float damage)
        {
            var to = target - from;
            float seconds = to.magnitude / Speed;
            var arrow = Instantiate(GameAssets.Prefab("Panah"), from, Quaternion.LookRotation(to)).AddComponent<Arrow>();
            arrow.velocity = to / seconds + Vector3.up * (Drop * seconds / 2);
            arrow.damage = damage;
            arrow.source = from;
            var trail = arrow.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = GameAssets.I.wisp;
            trail.time = 0.18f;
            trail.widthCurve = AnimationCurve.Linear(0, 0.09f, 1, 0);
            trail.startColor = Palette.Cream.Alpha(0.6f);
            trail.endColor = Palette.Cream.Alpha(0);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age > (stuck ? 60 : 5))
            {
                Destroy(gameObject);
                return;
            }
            if (stuck) WaitForPickup();
            else Fly();
        }

        void Fly()
        {
            velocity += Cuaca.I.Wind * (0.35f * Time.deltaTime);
            var tip = transform.position + transform.forward * Length;
            var next = tip + velocity * Time.deltaTime;
            bool wall = Physics.Linecast(tip, next, out var hit, Layers.World);
            var end = wall ? hit.point : next;
            var enemy = EnemyDirector.I.FirstStruck(tip, end, out var at, out bool head);
            if (Animal.FirstStruck(tip, enemy ? at : end, out var place, out bool vital) is { } animal)
            {
                Vfx.Slash(place, -velocity.normalized, Palette.Cream);
                Audio.Play(Sfx.Hit, 0.7f);
                if (vital) Hud.I.Float(Loc.T("Tepat di jantung", "Heart shot"), Palette.Gold);
                Hud.I.Number(place + Vector3.up * 0.4f, animal.Hurt(damage * (vital ? 2 : 1), source, true), vital);
                Destroy(gameObject);
                return;
            }
            if (enemy)
            {
                Vfx.Slash(at, -velocity.normalized, Palette.Cream);
                Audio.Play(Sfx.Hit, 0.7f);
                if (head) Hud.I.Float(Loc.T("Tepat di kepala", "Headshot"), Palette.Gold);
                Hud.I.Number(at + Vector3.up * 0.4f, enemy.Shot(damage, head), head);
                // The others hear it land and go looking in the direction it came from.
                foreach (var other in EnemyDirector.I.Within(at, 16))
                    if (other != enemy) other.Investigate(Vector3.Lerp(at, source, 0.7f));
                Destroy(gameObject);
                return;
            }
            if (wall)
            {
                stuck = true;
                age = 0;
                transform.position = hit.point - transform.forward * (Length - 0.12f);
                Audio.Play(Sfx.Step, 0.8f);
                EnemyDirector.I.Noise(hit.point, 9);
                landed.Enqueue(this);
                if (landed.Count > MostLanded && landed.Dequeue() is { } oldest && oldest) Destroy(oldest.gameObject);
                return;
            }
            transform.position += velocity * Time.deltaTime;
            velocity += Vector3.down * (Drop * Time.deltaTime);
            transform.rotation = Quaternion.LookRotation(velocity);
        }

        void WaitForPickup()
        {
            if (SaveSystem.Data.arrows >= PlayerBow.MaxArrows || (PlayerController.I.transform.position + Vector3.up * 0.6f - transform.position).sqrMagnitude > 2.2f) return;
            PlayerBow.AddArrows(1);
            Destroy(gameObject);
        }
    }
}
