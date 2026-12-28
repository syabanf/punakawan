using UnityEngine;

namespace Akik
{
    /// <summary>The southern sea: a disc of water that travels under the camera, fine near it and coarse at the horizon.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Laut : MonoBehaviour
    {
        const int Circles = 84, Spokes = 128;
        const float Reach = 1650;
        static readonly int Ombak = Shader.PropertyToID("_Ombak");

        /// <summary>Height of the waves, 1 on a fresh day.</summary>
        public static float Swell => 0.55f + 0.5f * Cuaca.I.Rain + 1.1f * Cuaca.I.Storm;

        void Awake()
        {
            var vertices = new Vector3[Circles * Spokes];
            var triangles = new int[(Circles - 1) * Spokes * 6];
            for (int c = 0, t = 0; c < Circles; c++)
                for (int s = 0; s < Spokes; s++)
                {
                    float r = Reach * Mathf.Pow(c / (Circles - 1f), 2.7f), a = (s + 0.5f * (c % 2)) / Spokes * 2 * Mathf.PI;
                    vertices[c * Spokes + s] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    if (c == Circles - 1) continue;
                    int here = c * Spokes + s, beside = c * Spokes + (s + 1) % Spokes;
                    foreach (int corner in new[] { here, beside, here + Spokes, beside, beside + Spokes, here + Spokes }) triangles[t++] = corner;
                }
            GetComponent<MeshFilter>().sharedMesh = new Mesh { name = "Laut", vertices = vertices, triangles = triangles, bounds = new Bounds(Vector3.zero, new Vector3(Reach * 2, 20, Reach * 2)) };
        }

        void LateUpdate()
        {
            var eye = Camera.main.transform.position;
            transform.position = new Vector3(eye.x, Siege.Sea, eye.z);
            Shader.SetGlobalFloat(Ombak, Swell);
        }
    }
}
