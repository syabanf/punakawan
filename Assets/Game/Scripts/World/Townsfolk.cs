using UnityEngine;

namespace Akik
{
    /// <summary>Someone living their day: walks a route in their own gait or works on the spot, greets the player, cowers from fights.</summary>
    [RequireComponent(typeof(CharacterAnim))]
    public class Townsfolk : MonoBehaviour
    {
        public Vector3 from, to;
        /// <summary>The walk between the two points, and what they do in place.</summary>
        public string gait = "Walk", rest = "Idle";

        const float GreetSeconds = 2.4f;
        CharacterAnim anim;
        bool outbound = true, walker;
        float waitUntil, greetUntil, nextGreeting, pace;
        Quaternion post;

        void Awake() => anim = GetComponent<CharacterAnim>();

        void Start()
        {
            walker = (to - from).sqrMagnitude > 1;
            post = transform.rotation;
            anim.Play(walker ? gait : rest, 0);
            anim.Scatter();
        }

        void Update()
        {
            var player = PlayerController.I.transform.position - transform.position;
            player.y = 0;
            if (EnemyDirector.I.InCombat && player.sqrMagnitude < 20 * 20)
            {
                pace = 0;
                anim.Play("Cower", 0.3f);
                return;
            }
            if (rest != "Sit" && player.sqrMagnitude < 9 && Time.time > nextGreeting && GameManager.Playing)
            {
                greetUntil = Time.time + GreetSeconds;
                nextGreeting = Time.time + Random.Range(25, 50);
            }
            if (Time.time < greetUntil)
            {
                pace = 0;
                Face(Quaternion.LookRotation(player));
                anim.Play("Greet", 0.35f);
                return;
            }
            if (walker) Stroll();
            else
            {
                Face(post);
                anim.Play(rest, 0.4f);
            }
        }

        void Stroll()
        {
            var gap = (outbound ? to : from) - transform.position;
            gap.y = 0;
            if (gap.magnitude < 0.5f)
            {
                outbound = !outbound;
                waitUntil = Time.time + Random.Range(2, 7);
            }
            bool waiting = Time.time < waitUntil;
            float off = Vector3.Angle(transform.forward, gap);
            // Turn first, then set off; nobody slides around a corner.
            pace = Mathf.MoveTowards(pace, waiting || off > 70 ? 0 : CharacterAnim.Stride(gait) * 1.2f, 1.4f * Time.deltaTime);
            if (!waiting) Face(Quaternion.LookRotation(gap));
            if (pace < 0.15f)
            {
                anim.Play(waiting ? rest : "Idle", 0.35f);
                return;
            }
            anim.Step(gait, pace, 0.3f);
            var next = transform.position + transform.forward * (pace * Time.deltaTime);
            if (Physics.Raycast(next + Vector3.up, Vector3.down, out var ground, 3, Layers.World)) next.y = ground.point.y;
            transform.position = next;
        }

        void Face(Quaternion goal) => transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 150 * Time.deltaTime);
    }
}
