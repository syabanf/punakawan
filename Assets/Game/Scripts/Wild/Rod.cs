using UnityEngine;

namespace Akik
{
    /// <summary>A bamboo pole that bends under load, with a line running from its tip to the float.</summary>
    public class Rod : MonoBehaviour
    {
        const float Length = 3;
        const int Joints = 16;

        class Part
        {
            public Mesh mesh;
            public Matrix4x4 back;
            /// <summary>Vertices in the space of the rod, whose butt is the origin and whose tip lies along +Z.</summary>
            public Vector3[] straight, bent;
        }

        Part[] parts;
        LineRenderer line;
        float shown = -1;

        /// <summary>How far the tip is pulled down, in metres.</summary>
        public float Bend { get; set; }
        /// <summary>The end of the line, and how far it hangs through.</summary>
        public Vector3 End { get; set; }
        public float Slack { get; set; }
        public Vector3 Tip => transform.TransformPoint(Bowed(new Vector3(0, 0, Length)));

        void Awake()
        {
            parts = System.Array.ConvertAll(GetComponentsInChildren<MeshFilter>(), f =>
            {
                var into = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                return new Part { mesh = f.mesh, back = into.inverse, straight = System.Array.ConvertAll(f.mesh.vertices, into.MultiplyPoint3x4), bent = new Vector3[f.mesh.vertexCount] };
            });
            line = gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = GameAssets.I.trail;
            line.startColor = line.endColor = Palette.Cream.Alpha(0.7f);
            line.widthMultiplier = 0.006f;
            line.positionCount = Joints;
        }

        void OnDestroy()
        {
            foreach (var p in parts) Destroy(p.mesh);
        }

        Vector3 Bowed(Vector3 v)
        {
            float t = Mathf.Clamp01(v.z / Length), drop = Mathf.Max(0, shown) * t * t;
            return new Vector3(v.x, v.y - drop, v.z - drop * drop * 0.22f);
        }

        void LateUpdate()
        {
            if (Mathf.Abs(Bend - shown) > 0.004f)
            {
                shown = shown < 0 ? Bend : Mathf.Lerp(shown, Bend, 12 * Time.deltaTime);
                foreach (var p in parts)
                {
                    for (int i = 0; i < p.bent.Length; i++) p.bent[i] = p.back.MultiplyPoint3x4(Bowed(p.straight[i]));
                    p.mesh.vertices = p.bent;
                }
            }
            var tip = Tip;
            for (int i = 0; i < Joints; i++)
            {
                float t = i / (Joints - 1f);
                line.SetPosition(i, Vector3.Lerp(tip, End, t) + Vector3.down * (Slack * 4 * t * (1 - t)));
            }
        }
    }
}
