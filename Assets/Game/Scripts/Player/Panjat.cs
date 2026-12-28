using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Climbing by holds. Each hand and foot grips a point on the wall and stays on it while the body passes, then lets go and
    /// takes the next one. A hand and the opposite foot move together, and the distance climbed drives them, so nothing slides.
    /// </summary>
    [DefaultExecutionOrder(-15), RequireComponent(typeof(CharacterAnim))]
    public class Panjat : MonoBehaviour
    {
        class Limb
        {
            public Transform root, middle, end;
            public bool hand;
            /// <summary>-1 left, 1 right.</summary>
            public float side;
            /// <summary>Turns the end bone from "fingers up, palm forward" (or "toes forward") into its own axes.</summary>
            public Quaternion axes;
            /// <summary>Where the wrist or ankle leaves from and goes to, and how far along it is. 1 means it holds.</summary>
            public Vector3 from, to;
            public float moved = 1;
            public Vector3 At(Vector3 normal) => Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, moved)) + normal * (Mathf.Sin(moved * Mathf.PI) * (hand ? 0.1f : 0.14f));
        }

        /// <summary>Metres climbed until the same hand moves again, and the part of that it spends in the air.</summary>
        public const float Cycle = 0.96f;
        const float Swing = 0.38f;

        readonly Limb[] limbs = new Limb[4];
        Transform hips, chest, head;
        Vector3 last, normal, way;
        float travelled, weight, ledgeUntil, ledgeFor;
        int turn;
        float reachSide;

        /// <summary>True between two moves, when both arms pull.</summary>
        public bool Pulling { get; private set; }

        /// <summary>The hands are on the wall and cannot carry a weapon.</summary>
        public bool Holding => weight > 0.2f;

        void Awake()
        {
            hips = Kain.Find(transform, "hips");
            chest = Kain.Find(transform, "chest");
            head = Kain.Find(transform, "head");
            var skin = GetComponentInChildren<SkinnedMeshRenderer>();
            for (int i = 0; i < 4; i++)
            {
                bool hand = i < 2;
                float side = i % 2 == 0 ? -1 : 1;
                string s = side < 0 ? ".L" : ".R";
                var limb = limbs[i] = new Limb
                {
                    root = Kain.Find(transform, (hand ? "upperarm" : "thigh") + s), middle = Kain.Find(transform, (hand ? "forearm" : "shin") + s),
                    end = Kain.Find(transform, (hand ? "hand" : "foot") + s), hand = hand, side = side,
                };
                // In the rest pose the arms hang with the palms towards the thighs and the feet point ahead.
                var rest = Rest(skin, limb.end);
                var fingers = (rest.GetPosition() - Rest(skin, limb.middle).GetPosition()).normalized;
                var own = hand ? Quaternion.LookRotation(Vector3.right * -side, fingers) : Quaternion.identity;
                limb.axes = Quaternion.Inverse(own) * rest.rotation;
            }
        }

        /// <summary>A bone of the rest pose, seen from the character.</summary>
        Matrix4x4 Rest(SkinnedMeshRenderer skin, Transform bone) =>
            transform.worldToLocalMatrix * skin.transform.localToWorldMatrix * skin.sharedMesh.bindposes[System.Array.IndexOf(skin.bones, bone)].inverse;

        /// <summary>Takes hold of the wall with all four limbs.</summary>
        public void Grab(Vector3 wall)
        {
            normal = wall;
            last = transform.position;
            travelled = 0;
            way = Vector3.up;
            foreach (var limb in limbs) Send(limb, 0.12f);
        }

        /// <summary>Both hands on the edge of a ledge while the body rises past it.</summary>
        public void Ledge(Vector3 edge, Vector3 wall, float seconds)
        {
            normal = wall;
            ledgeFor = seconds;
            ledgeUntil = Time.time + seconds;
            weight = Mathf.Max(weight, 0.5f);
            foreach (var limb in limbs)
            {
                if (!limb.hand) continue;
                limb.from = limb.end.position;
                limb.to = edge + Vector3.Cross(Vector3.up, -wall) * (limb.side * 0.24f) + wall * 0.03f + Vector3.up * 0.04f;
                limb.moved = 0;
            }
        }

        /// <summary>Follows the climbing body; called after it has moved.</summary>
        public void Climb(Vector3 wall)
        {
            normal = wall;
            var step = transform.position - last;
            last = transform.position;
            float far = step.magnitude;
            if (far > 0.5f)
            {
                Grab(wall);
                return;
            }
            if (far > 1e-4f) way = Vector3.Slerp(way, step / far, 0.3f).normalized;
            travelled += far;
            bool swinging = false;
            foreach (var limb in limbs)
            {
                if (limb.moved >= 1) continue;
                limb.moved = Mathf.Min(1, limb.moved + Mathf.Max(far / (Cycle * Swing), 2.5f * Time.deltaTime));
                swinging |= limb.moved < 1;
            }
            Pulling = !swinging;
            if (swinging || travelled < Cycle / 2) return;
            travelled = 0;
            turn = 1 - turn;
            // Left hand with right foot, then right hand with left foot.
            Send(limbs[turn], Cycle * (Swing + (1 - Swing) / 2));
            Send(limbs[3 - turn], Cycle * (Swing + (1 - Swing) / 2));
        }

        /// <summary>Picks the next hold: as far ahead as the body will have passed it by when the limb lets go again.</summary>
        void Send(Limb limb, float ahead)
        {
            var side = Vector3.Cross(Vector3.up, -normal);
            var home = transform.position + side * (limb.side * (limb.hand ? 0.23f : 0.17f)) + Vector3.up * (limb.hand ? 1.6f : 0.42f) + way * ahead;
            limb.from = limb.end.position;
            limb.moved = 0;
            limb.to = Hold(home, side) + normal * (limb.hand ? 0.015f : 0.17f) - Vector3.up * (limb.hand ? 0.1f : 0.03f);
        }

        /// <summary>The nearest solid spot of the wall. The wide feeler finds the rail or ledge that stands out within a hand's breadth.</summary>
        Vector3 Hold(Vector3 home, Vector3 side)
        {
            for (int i = 0; i < 9; i++)
            {
                var off = i == 0 ? Vector3.zero : Quaternion.AngleAxis(i * 90, normal) * side * (i < 5 ? 0.14f : 0.28f);
                if (Physics.SphereCast(home + off + normal * 0.45f, 0.2f, -normal, out var hit, 1.2f, Layers.World)) return hit.point;
            }
            return home - normal * 0.42f;
        }

        void LateUpdate()
        {
            bool climbing = PlayerController.I.Motion == Motion.Climb, ledge = Time.time < ledgeUntil;
            weight = Mathf.MoveTowards(weight, climbing || ledge ? 1 : 0, 7 * Time.deltaTime);
            if (weight <= 0) return;
            float hold = weight;
            if (ledge)
            {
                float left = (ledgeUntil - Time.time) / ledgeFor;
                hold *= Mathf.SmoothStep(0, 1, left * 3);
                foreach (var limb in limbs)
                    if (limb.hand) limb.moved = Mathf.MoveTowards(limb.moved, 1, 9 * Time.deltaTime);
            }
            else if (climbing) Body(hold);
            foreach (var limb in limbs)
                if (climbing || limb.hand) Grip(limb, hold);
        }

        /// <summary>The weight hangs under the arm that holds, the other shoulder goes up with the reaching hand, the eyes follow it.</summary>
        void Body(float hold)
        {
            float high = 0;
            for (int i = 0; i < 2; i++) high += limbs[i].side * Vector3.Dot(limbs[i].At(normal) - transform.position, Vector3.up);
            reachSide = Mathf.Lerp(reachSide, Mathf.Clamp(high * 2.4f, -1, 1), 10 * Time.deltaTime);
            var side = Vector3.Cross(Vector3.up, -normal);
            hips.position += (side * (-0.05f * reachSide) - Vector3.up * 0.06f) * hold;
            hips.rotation = Quaternion.AngleAxis(-7 * reachSide * hold, -normal) * hips.rotation;
            chest.rotation = Quaternion.AngleAxis(12 * reachSide * hold, -normal) * Quaternion.AngleAxis(-9 * reachSide * hold, Vector3.up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(9 * reachSide * hold, Vector3.up) * Quaternion.AngleAxis(-12 * hold, side) * head.rotation;
        }

        void Grip(Limb limb, float hold)
        {
            var side = Vector3.Cross(Vector3.up, -normal) * limb.side;
            var pole = limb.hand ? side * 0.7f - Vector3.up * 0.7f + normal * 0.5f : side * 0.8f + Vector3.up * 0.35f - normal * 0.25f;
            Quaternion upper = limb.root.rotation, lower = limb.middle.rotation, tip = limb.end.rotation;
            Sendi.Reach(limb.root, limb.middle, limb.end, limb.At(normal), pole);
            var grip = limb.hand
                ? Quaternion.LookRotation(-normal, Vector3.up + side * 0.25f)
                : Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(-30, 14 * limb.side, 0);
            Quaternion a = limb.root.rotation, b = limb.middle.rotation;
            limb.root.rotation = Quaternion.Slerp(upper, a, hold);
            limb.middle.rotation = Quaternion.Slerp(lower, b, hold);
            limb.end.rotation = Quaternion.Slerp(tip, grip * limb.axes, hold);
        }
    }
}
