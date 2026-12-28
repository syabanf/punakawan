using UnityEngine;

namespace Akik
{
    /// <summary>A duck that paddles about, preens, and scoots over the water in a spray when it is alarmed.</summary>
    public class Duck : Animal
    {
        const float Draught = 0.13f, Roam = 9, Paddle = 0.55f, Scoot = 5.2f;

        Vector3 goal, velocity;
        float restUntil, scareUntil, nextSpray, surface;

        public override Vector3 Velocity => velocity;

        protected override void Start()
        {
            base.Start();
            surface = Waters.Surface(home.x, home.z) ?? home.y;
            home.y = goal.y = surface;
            goal = transform.position = home;
            restUntil = Time.time + Random.Range(0, 5f);
        }

        protected override void Live()
        {
            var player = PlayerController.I;
            float d = (Hunter - transform.position).magnitude;
            float bold = player.Hidden ? 2 : player.Crouching ? 6 : player.Speed > 7 ? 15 : player.Speed > 1 ? 10 : 5;
            if (d < bold) Startle(Hunter);

            bool scared = Time.time < scareUntil;
            var gap = Flat(goal - transform.position);
            if (gap.magnitude < 0.3f)
            {
                velocity = Vector3.zero;
                Play(Time.time < restUntil && Mathf.Repeat(home.x, 1) < 0.5f ? "Makan" : "Diam");
                if (scared) Away(Hunter);
                else if (Time.time > restUntil)
                {
                    restUntil = Time.time + Random.Range(4, 11f);
                    Pick(home + Flat(Random.insideUnitSphere) * Roam);
                }
            }
            else
            {
                Play("Diam");
                float pace = scared ? Scoot : Paddle;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(gap), (scared ? 7 : 1.6f) * Time.deltaTime);
                velocity = Vector3.MoveTowards(velocity, transform.forward * pace, (scared ? 14 : 1) * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
                if (velocity.magnitude > 2.5f && Time.time > nextSpray)
                {
                    nextSpray = Time.time + 0.07f;
                    Vfx.Splash(Level(transform.position), 0.35f);
                }
            }
            // Bobs on the ripples, and rises out of the water when it scoots.
            float lift = Mathf.Clamp01(velocity.magnitude / Scoot);
            var at = Level(transform.position);
            at.y += -Draught + 0.012f * Mathf.Sin(Time.time * 1.9f + home.x * 3) + 0.12f * lift;
            transform.position = at;
            model.localRotation = Quaternion.Euler(-16 * lift, 180, 0);
        }

        Vector3 Level(Vector3 at) => new(at.x, surface, at.z);

        /// <summary>Takes a goal only if there is water all the way.</summary>
        bool Pick(Vector3 to)
        {
            var from = transform.position;
            for (float t = 0.34f; t < 1.01f; t += 0.33f)
            {
                var p = Vector3.Lerp(from, to, t);
                if (Waters.Surface(p.x, p.z) == null) return false;
            }
            goal = to;
            return true;
        }

        void Away(Vector3 from)
        {
            var way = Flat(transform.position - from).normalized;
            foreach (float turn in new[] { 0, 40, -40, 80, -80, 120, -120 })
                for (float reach = 12; reach > 3; reach -= 4)
                    if (Pick(transform.position + Quaternion.Euler(0, turn, 0) * way * reach)) return;
        }

        public override void Hear(Vector3 at) => Startle(at);

        public override void Startle(Vector3 from)
        {
            if (Dead) return;
            bool calm = Time.time > scareUntil;
            scareUntil = Time.time + 2.5f;
            if (!calm) return;
            Audio.Play(Sfx.Quack, 0.5f, 0.15f);
            Away(from);
        }

        protected override void Fall()
        {
            velocity = Vector3.zero;
            animator.speed = 0;
            Vfx.Splash(Level(transform.position), 0.8f);
            // It floats on its side.
            transform.position = Level(transform.position) + Vector3.down * 0.06f;
            model.localRotation = Quaternion.Euler(0, 180, 105);
        }

        protected override void Rise()
        {
            goal = home;
            scareUntil = 0;
            Play("Diam");
        }
    }
}
