using UnityEngine;

namespace Akik
{
    /// <summary>Bends a limb of two bones so that its end reaches a point.</summary>
    public static class Sendi
    {
        /// <summary>Keeps the plane the joint already bends in.</summary>
        public static void Reach(Transform root, Transform middle, Transform end, Vector3 goal)
        {
            Vector3 a = root.position, b = middle.position, c = end.position;
            float upper = Vector3.Distance(a, b), lower = Vector3.Distance(b, c), reach = Mathf.Clamp(Vector3.Distance(a, goal), 0.1f, (upper + lower) * 0.998f);
            var plane = Vector3.Cross(c - a, b - a);
            if (plane.sqrMagnitude < 1e-6f) return;
            float now = Vector3.SignedAngle(c - a, b - a, plane), wish = Corner(upper, reach, lower);
            root.rotation = Quaternion.AngleAxis(wish - now, plane) * root.rotation;
            b = middle.position;
            c = end.position;
            float bent = Vector3.SignedAngle(a - b, c - b, plane), open = Corner(upper, lower, reach);
            middle.rotation = Quaternion.AngleAxis(Mathf.Sign(bent) * open - bent, plane) * middle.rotation;
            root.rotation = Quaternion.FromToRotation(end.position - a, goal - a) * root.rotation;
        }

        /// <summary>Reaches the point with the elbow or knee turned towards a direction.</summary>
        public static void Reach(Transform root, Transform middle, Transform end, Vector3 goal, Vector3 pole)
        {
            Reach(root, middle, end, goal);
            var axis = (end.position - root.position).normalized;
            var from = Vector3.ProjectOnPlane(middle.position - root.position, axis);
            var to = Vector3.ProjectOnPlane(pole, axis);
            if (from.sqrMagnitude > 1e-6f && to.sqrMagnitude > 1e-6f) root.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(from, to, axis), axis) * root.rotation;
        }

        /// <summary>The angle between two sides of a triangle, in degrees.</summary>
        static float Corner(float a, float b, float opposite) => Mathf.Acos(Mathf.Clamp((a * a + b * b - opposite * opposite) / (2 * a * b), -1, 1)) * Mathf.Rad2Deg;
    }
}
