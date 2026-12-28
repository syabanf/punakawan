using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Akik
{
    /// <summary>
    /// A four-legged animal. It grazes, lifts its head when it notices something, and bolts with its herd.
    /// A boar that is wounded or crowded charges instead.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Beast : Animal
    {
        [SerializeField] float walk = 1.2f, run = 10.4f, walkStride = 1.28f, runStride = 12.76f, damage;

        const float Roam = 11, FleeSeconds = 6;

        NavMeshAgent agent;
        Vector3 heard;
        float awareness, restUntil, fleeUntil, nextPath, listenUntil, nextCharge;
        bool grazing;
        Coroutine charge;

        bool Fierce => damage > 0;
        public override Vector3 Velocity => agent.enabled ? agent.velocity : Vector3.zero;

        public void Move(float walk, float run, float walkStride, float runStride, float damage)
        {
            this.walk = walk;
            this.run = run;
            this.walkStride = walkStride;
            this.runStride = runStride;
            this.damage = damage;
        }

        protected override void Awake()
        {
            base.Awake();
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
        }

        protected override void Start()
        {
            base.Start();
            agent.enabled = true;
        }

        protected override void Live()
        {
            Settle();
            if (charge != null) return;
            if (Time.time < fleeUntil)
            {
                Flee();
                return;
            }
            float rate = Notice();
            awareness = Mathf.Clamp01(awareness + (rate > 0 ? rate : Time.time < listenUntil ? 0 : -0.22f) * Time.deltaTime);
            if (rate > 0) heard = Hunter;
            if (awareness >= 1)
            {
                Startle(Hunter);
                return;
            }
            if (awareness > 0.35f)
            {
                Stop();
                Turn(heard - transform.position, 3);
                Play("Diam", 1, 0.25f);
                return;
            }
            Graze();
        }

        /// <summary>How fast the hunter is being noticed. Ears work all round, eyes everywhere but straight behind.</summary>
        float Notice()
        {
            var player = PlayerController.I;
            if (player.Motion == Motion.Dead) return 0;
            var to = Hunter - transform.position;
            float d = to.magnitude;
            if (player.Hidden) return d < 1.4f ? 2 : 0;
            if (!player.Crouching && player.Speed > 7 && d < 22) return 1.6f;
            if (!player.Crouching && player.Speed > 2.5f && d < 13) return 1.1f;
            float range = (player.Crouching ? 9 : 24) * Wardrobe.Perks.sight;
            if (d > range || Vector3.Angle(transform.forward, Flat(to)) > 125) return 0;
            if (Physics.Linecast(Chest + Vector3.up * 0.3f, Hunter + Vector3.up * (player.Crouching ? 0.8f : 1.4f), Layers.World)) return 0;
            return Mathf.Lerp(1.6f, 0.3f, d / range);
        }

        void Graze()
        {
            if (agent.isOnNavMesh && agent.hasPath && agent.remainingDistance > 0.4f)
            {
                Turn(agent.desiredVelocity, 4);
                Play("Jalan", Mathf.Clamp(agent.velocity.magnitude / walkStride, 0.4f, 2), 0.3f);
                return;
            }
            Play(grazing ? "Makan" : "Diam", 1, 0.4f);
            if (Time.time < restUntil) return;
            // Mostly they eat where they stand and take a few steps in between.
            grazing = Random.value < 0.75f;
            restUntil = Time.time + Random.Range(5, 12f);
            if (Random.value < 0.6f) Go(home + Flat(Random.insideUnitSphere) * Roam, walk);
        }

        public override void Hear(Vector3 at)
        {
            if (Dead || charge != null || Time.time < fleeUntil) return;
            heard = at;
            awareness = Mathf.Min(0.95f, Mathf.Max(awareness + 0.25f, 0.5f));
            listenUntil = Time.time + 4;
        }

        public override void Startle(Vector3 from)
        {
            if (Dead || charge != null) return;
            if (Fierce && Time.time > nextCharge && (Vigour < 1 || (Hunter - transform.position).magnitude < 9) && PlayerController.I.Motion != Motion.Dead)
            {
                charge = StartCoroutine(Charge());
                return;
            }
            heard = from;
            if (Time.time > fleeUntil)
            {
                nextPath = 0;
                foreach (var other in Within(transform.position, 13))
                    if (other != this && other is Beast { Fierce: false } b && Time.time > b.fleeUntil) b.Bolt(from);
            }
            Bolt(from);
        }

        void Bolt(Vector3 from)
        {
            heard = from;
            fleeUntil = Time.time + FleeSeconds;
            awareness = 0.6f;
        }

        void Flee()
        {
            if (Time.time > nextPath)
            {
                nextPath = Time.time + 1.1f;
                var way = Flat(transform.position - Hunter).normalized;
                // Try straight away first, then ever wider to the sides.
                foreach (float turn in new[] { Random.Range(-18, 18f), 45, -45, 85, -85, 130 })
                {
                    var goal = transform.position + Quaternion.Euler(0, turn, 0) * way * 20;
                    if (!NavMesh.SamplePosition(goal, out var spot, 5, NavMesh.AllAreas) || Waters.Depth(spot.position) > 0.35f) continue;
                    // A wounded animal tires, so that it can be run down.
                    Go(spot.position, run * Mathf.Lerp(0.5f, 1, Vigour));
                    break;
                }
                if ((transform.position - Hunter).magnitude < 26) fleeUntil = Mathf.Max(fleeUntil, Time.time + 1.5f);
            }
            if (agent.velocity.sqrMagnitude < 0.3f)
            {
                Play("Diam");
                return;
            }
            Turn(agent.velocity, 9);
            Play("Lari", Mathf.Clamp(agent.velocity.magnitude / runStride, 0.55f, 2.3f), 0.12f);
        }

        /// <summary>Paws the ground, then runs straight at the hunter and a little past.</summary>
        IEnumerator Charge()
        {
            const float windup = 0.75f, past = 5;
            Stop();
            Play("Seruduk", 1, 0.1f);
            Vfx.Glint(Chest + Vector3.up * 0.5f, Palette.Red);
            Audio.Play(Sfx.Grunt, 0.8f);
            for (float t = 0; t < windup; t += Time.deltaTime)
            {
                Turn(Hunter - transform.position, 9);
                yield return null;
            }
            float length = Mathf.Min((Hunter - transform.position).magnitude + past, 22);
            bool struck = false;
            Play("Lari", Mathf.Min(run / runStride, 2.3f), 0.08f);
            for (float gone = 0; gone < length && !Dead && agent.isOnNavMesh; gone += run * Time.deltaTime)
            {
                if (gone < length - past - 2) Turn(Hunter - transform.position, 2.2f);
                var before = transform.position;
                agent.Move(transform.forward * (run * Time.deltaTime));
                if ((transform.position - before).magnitude < run * Time.deltaTime * 0.2f && gone > 1) break;
                if (!struck && Flat(Hunter - transform.position).magnitude < 1.35f && Mathf.Abs(Hunter.y - transform.position.y) < 1.2f)
                {
                    struck = true;
                    var player = PlayerController.I;
                    if (player.DodgeFresh) player.GetComponent<PlayerCombat>().DodgedPerfectly();
                    else if (!player.Invulnerable)
                    {
                        PlayerStats.I.Hurt(damage);
                        player.Push(transform.forward * 0.8f);
                        CameraRig.I.Shake(0.6f);
                    }
                }
                yield return null;
            }
            Vfx.Dust(transform.position, 2, 6);
            Play("Diam", 1, 0.15f);
            yield return new WaitForSeconds(0.9f);
            nextCharge = Time.time + Random.Range(0.4f, 1.6f);
            charge = null;
            // After a pass it either turns round for another or has had enough.
            if (Health < 25 || (Hunter - transform.position).magnitude > 16) Bolt(Hunter);
            else awareness = 0.9f;
        }

        protected override void Fall()
        {
            StopAllCoroutines();
            charge = null;
            fleeUntil = 0;
            agent.enabled = false;
            Play("Mati", 1.3f, 0.08f);
        }

        protected override void Rise()
        {
            agent.enabled = true;
            agent.Warp(home);
            awareness = 0;
            Play("Diam");
        }

        void Go(Vector3 to, float pace)
        {
            if (!agent.isOnNavMesh || !NavMesh.SamplePosition(to, out var spot, 4, NavMesh.AllAreas) || Waters.Depth(spot.position) > 0.35f) return;
            agent.isStopped = false;
            agent.speed = pace;
            agent.SetDestination(spot.position);
        }

        void Stop()
        {
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        void Turn(Vector3 way, float pace)
        {
            way = Flat(way);
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), pace * Time.deltaTime);
        }

        /// <summary>Lays the body along the slope it stands on.</summary>
        void Settle()
        {
            if (!Physics.Raycast(transform.position + Vector3.up, Vector3.down, out var ground, 2.5f, Layers.World) || ground.normal.y < 0.7f) return;
            var level = Quaternion.FromToRotation(Vector3.up, transform.InverseTransformDirection(ground.normal));
            model.localRotation = Quaternion.Slerp(model.localRotation, level * Quaternion.Euler(0, 180, 0), 6 * Time.deltaTime);
        }
    }
}
