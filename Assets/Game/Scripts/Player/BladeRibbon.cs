using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>Draws the surface a weapon sweeps through the air, from where the blade was in the last moments.</summary>
    public class BladeRibbon : MonoBehaviour
    {
        struct Sample
        {
            public Vector3 grip, tip;
            public float time;
        }

        const int Between = 5;

        public bool Drawing;
        float from, to, life;
        Color color;
        readonly List<Sample> samples = new();
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<Color> colors = new();
        readonly List<int> triangles = new();
        Mesh mesh;
        GameObject sheet;

        /// <summary>The part of the weapon that cuts, in metres along its length.</summary>
        public static BladeRibbon Attach(Transform weapon, float from, float to, Color color, float life = 0.2f)
        {
            var ribbon = weapon.gameObject.AddComponent<BladeRibbon>();
            ribbon.from = from;
            ribbon.to = to;
            ribbon.color = color;
            ribbon.life = life;
            return ribbon;
        }

        void Awake()
        {
            mesh = new Mesh { name = "Sabetan" };
            mesh.MarkDynamic();
            sheet = new GameObject("Sabetan", typeof(MeshFilter), typeof(MeshRenderer));
            sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = sheet.GetComponent<Renderer>();
            r.sharedMaterial = GameAssets.I.ribbon;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            Destroy(sheet);
            Destroy(mesh);
        }

        void LateUpdate()
        {
            samples.RemoveAll(s => Time.time - s.time > life);
            if (Drawing)
                samples.Add(new Sample { grip = transform.TransformPoint(Vector3.forward * from), tip = transform.TransformPoint(Vector3.forward * to), time = Time.time });
            sheet.SetActive(samples.Count > 1);
            if (samples.Count > 1) Rebuild();
        }

        void Rebuild()
        {
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            triangles.Clear();
            for (int i = 0; i < samples.Count - 1; i++)
            {
                Sample a = samples[Mathf.Max(0, i - 1)], b = samples[i], c = samples[i + 1], d = samples[Mathf.Min(samples.Count - 1, i + 2)];
                for (int k = 0; k < Between || k == Between && i == samples.Count - 2; k++)
                {
                    float t = k / (float)Between, age = Mathf.Clamp01((Time.time - Mathf.Lerp(b.time, c.time, t)) / life);
                    vertices.Add(Curve(a.grip, b.grip, c.grip, d.grip, t));
                    vertices.Add(Curve(a.tip, b.tip, c.tip, d.tip, t));
                    uv.Add(new Vector2(age, 0));
                    uv.Add(new Vector2(age, 1));
                    colors.Add(color);
                    colors.Add(color);
                    int n = vertices.Count;
                    if (n < 4) continue;
                    triangles.AddRange(new[] { n - 4, n - 3, n - 2, n - 2, n - 3, n - 1 });
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));
    }
}
