using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// What the clips leave out of a living body: joints that lag and settle, breath, eyes that follow what matters,
    /// feet that find the ground, and a jolt where a blow lands. It works on the finished pose of every frame.
    /// </summary>
    [DefaultExecutionOrder(-20), RequireComponent(typeof(CharacterAnim))]
    public class Luwes : MonoBehaviour
    {
        class Joint
        {
            public Transform bone;
            /// <summary>Stiffness and damping of its spring, how much of the lag shows, and its share of a turned gaze.</summary>
            public float stiffness, damping, share, gaze;
            public Quaternion goal, now;
            public Vector3 spin;
        }

        class Leg
        {
            public Transform thigh, shin, foot;
            public float lift;
            public Vector3 normal = Vector3.up;
        }

        /// <summary>Clips in which the head is free to look around and both feet stand on the ground.</summary>
        static readonly HashSet<string> Free = new()
        {
            "Idle", "Guard", "StaffGuard", "Fists", "Walk", "Run", "Sprint", "CrouchIdle", "CrouchWalk", "Talk", "Listen", "Greet", "Stroll", "WalkF", "Haunt",
        };

        const float Seen = 32, MostLag = 26;

        CharacterAnim anim;
        Enemy enemy;
        bool raka;
        Renderer skin;
        Transform hips;
        readonly List<Joint> joints = new();
        readonly List<Leg> legs = new();
        Vector2 gaze;
        Vector3 last;
        float seed, effort, drop, planted;
        bool settled;

        void Start()
        {
            anim = GetComponent<CharacterAnim>();
            enemy = GetComponent<Enemy>();
            raka = GetComponent<PlayerController>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            hips = Kain.Find(transform, "hips");
            seed = Random.value * 100;
            Add("spine", 520, 34, 0.5f, 0.12f);
            Add("chest", 420, 27, 0.6f, 0.2f);
            Add("neck", 360, 24, 0.6f, 0.28f);
            Add("head", 300, 20, 0.6f, 0.4f);
            foreach (string side in new[] { ".L", ".R" })
            {
                Add("upperarm" + side, 420, 24, 0.55f, 0);
                Add("forearm" + side, 330, 19, 0.6f, 0);
                Add("hand" + side, 260, 15, 0.65f, 0);
                legs.Add(new Leg { thigh = Kain.Find(transform, "thigh" + side), shin = Kain.Find(transform, "shin" + side), foot = Kain.Find(transform, "foot" + side) });
            }
        }

        void Add(string bone, float stiffness, float damping, float share, float look) =>
            joints.Add(new Joint { bone = Kain.Find(transform, bone), stiffness = stiffness, damping = damping, share = share, gaze = look });

        /// <summary>A blow shakes the upper body along its direction. A force of 1 is a light hit.</summary>
        public void Jolt(Vector3 direction, float force)
        {
            var axis = Vector3.Cross(Vector3.up, direction.normalized);
            for (int i = 0; i < 4; i++) joints[i].spin += (axis + Random.insideUnitSphere * 0.35f) * (force * (4 + 2 * i));
        }

        void LateUpdate()
        {
            // An unseen animator stops writing the pose, and this would then add to its own result.
            if (!skin.isVisible || (transform.position - Camera.main.transform.position).sqrMagnitude > Seen * Seen)
            {
                settled = false;
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if ((transform.position - last).sqrMagnitude > 9) settled = false;
            float pace = dt > 0 ? (transform.position - last).magnitude / dt : 0;
            last = transform.position;
            bool free = Free.Contains(anim.Current);
            effort = Mathf.MoveTowards(effort, Mathf.InverseLerp(2, 8, pace), (pace > 3 ? 0.35f : 0.08f) * dt);
            planted = Mathf.MoveTowards(planted, free && (!raka || PlayerController.I.Motion == Motion.Ground) ? 1 : 0, 6 * dt);

            Look(free, dt);
            Spring(dt);
            if (planted > 0) Stand(dt);
            settled = true;
        }

        void Look(bool free, float dt)
        {
            var goal = Vector2.zero;
            if (free && Interest() is { } point)
            {
                var way = transform.InverseTransformDirection(point - joints[3].bone.position);
                float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                // Nobody looks over the shoulder for long.
                if (Mathf.Abs(yaw) < 110) goal = new Vector2(Mathf.Clamp(yaw, -68, 68), Mathf.Clamp(-Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, -28, 30));
            }
            gaze = Vector2.Lerp(gaze, goal, 1 - Mathf.Exp(-5 * dt));
        }

        Vector3? Interest()
        {
            var player = PlayerController.I;
            if (!raka)
            {
                var face = player.transform.position + Vector3.up * 1.6f;
                float reach = enemy ? enemy.Aware || enemy.Suspicion > 0.3f ? 25 : 0 : 6;
                return (face - transform.position).sqrMagnitude < reach * reach ? face : null;
            }
            if (Kunci.I.Target is { } held) return held.Core + Vector3.up * 0.4f;
            Vector3? best = null;
            float nearest = 12;
            foreach (var foe in EnemyDirector.I.Foes)
            {
                float d = Vector3.Distance(foe.Core, transform.position);
                if (d > nearest) continue;
                nearest = d;
                best = foe.Core + Vector3.up * 0.4f;
            }
            return best ?? (GameManager.Playing ? Camera.main.transform.position + Camera.main.transform.forward * 30 : null);
        }

        void Spring(float dt)
        {
            float t = Time.time + seed;
            float breath = Mathf.Sin(t * Mathf.Lerp(1.7f, 4.6f, effort)) * Mathf.Lerp(1.3f, 3.4f, effort);
            float sway = (Mathf.PerlinNoise(t * 0.23f, seed) - 0.5f) * 5, nod = (Mathf.PerlinNoise(seed, t * 0.31f) - 0.5f) * 4;
            foreach (var j in joints) j.goal = j.bone.rotation;
            Vector3 right = transform.right, forward = transform.forward;
            float turn = 0, tip = 0;
            for (int i = 0; i < 4; i++)
            {
                turn += joints[i].gaze * gaze.x;
                tip += joints[i].gaze * gaze.y;
                float alive = i == 1 ? -breath : i == 3 ? breath * 0.6f + nod * planted : 0;
                joints[i].goal = Quaternion.AngleAxis(turn, transform.up) * Quaternion.AngleAxis(tip + alive, right) * Quaternion.AngleAxis(sway * planted * (i < 2 ? 1 : -0.4f), forward) * joints[i].goal;
            }
            // The arms ride on the ribs.
            var ribs = Quaternion.AngleAxis(joints[0].gaze * gaze.x + joints[1].gaze * gaze.x, transform.up);
            for (int i = 4; i < joints.Count; i++) joints[i].goal = ribs * Quaternion.AngleAxis(-breath * 0.5f, right) * joints[i].goal;

            foreach (var j in joints)
            {
                if (!settled)
                {
                    j.now = j.goal;
                    j.spin = Vector3.zero;
                }
                (j.goal * Quaternion.Inverse(j.now)).ToAngleAxis(out float angle, out var axis);
                if (angle > 180) angle -= 360;
                if (Mathf.Abs(angle) > 0.01f) j.spin += axis * (angle * Mathf.Deg2Rad * j.stiffness * dt);
                j.spin *= Mathf.Exp(-j.damping * dt);
                j.now = Quaternion.AngleAxis(j.spin.magnitude * dt * Mathf.Rad2Deg, j.spin.normalized) * j.now;
                j.now = Quaternion.RotateTowards(j.goal, j.now, MostLag);
                j.bone.rotation = Quaternion.Slerp(j.goal, j.now, j.share);
            }
        }

        /// <summary>Both soles meet the ground under them, on steps and slopes too; the hips come down to the lower foot.</summary>
        void Stand(float dt)
        {
            float root = transform.position.y, low = 0;
            foreach (var leg in legs)
            {
                var from = leg.foot.position;
                from.y = root + 0.6f;
                float lift = 0;
                var normal = Vector3.up;
                if (Physics.Raycast(from, Vector3.down, out var hit, 1.1f, Layers.World))
                {
                    lift = hit.point.y - root;
                    normal = hit.normal;
                }
                float ease = settled ? 1 - Mathf.Exp(-14 * dt) : 1;
                leg.lift = Mathf.Lerp(leg.lift, lift, ease);
                leg.normal = Vector3.Slerp(leg.normal, normal, ease);
                low = Mathf.Min(low, leg.lift);
            }
            drop = Mathf.Max(low, -0.32f) * planted;
            var goals = new Vector3[2];
            for (int i = 0; i < 2; i++) goals[i] = legs[i].foot.position + Vector3.up * (legs[i].lift * planted);
            hips.position += Vector3.up * drop;
            for (int i = 0; i < 2; i++)
            {
                var foot = legs[i].foot;
                var sole = foot.rotation;
                Sendi.Reach(legs[i].thigh, legs[i].shin, foot, goals[i]);
                foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, legs[i].normal), planted) * sole;
            }
        }
    }
}
