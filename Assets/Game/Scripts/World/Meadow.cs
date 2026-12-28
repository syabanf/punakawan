using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>Grows grass around the camera. Each cell plants the same tufts every time, thick where the terrain is grass and none on paths.</summary>
    public class Meadow : MonoBehaviour
    {
        public Terrain[] lands;
        public Mesh tuft;
        public Material material;

        const float Cell = 8, Reach = 46, Spacing = 0.62f;
        const int Batch = 400;

        class Patch
        {
            public Matrix4x4[] tufts;
            public Bounds bounds;
        }

        readonly Dictionary<Vector2Int, Patch> patches = new();
        readonly Plane[] frustum = new Plane[6];
        readonly Matrix4x4[] batch = new Matrix4x4[Batch];
        float[][,,] covers;
        RenderParams look;
        int filled;

        void Start()
        {
            covers = System.Array.ConvertAll(lands, l => l.terrainData.GetAlphamaps(0, 0, l.terrainData.alphamapWidth, l.terrainData.alphamapHeight));
            look = new RenderParams(material) { receiveShadows = true, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            GeometryUtility.CalculateFrustumPlanes(cam, frustum);
            var eye = cam.transform.position;
            int cx = Mathf.FloorToInt(eye.x / Cell), cz = Mathf.FloorToInt(eye.z / Cell), reach = Mathf.CeilToInt(Reach / Cell);
            look.worldBounds = new Bounds(eye, Vector3.one * (Reach * 2));
            // Growing a cell takes a moment, so only a few new ones per frame.
            int budget = patches.Count == 0 ? int.MaxValue : 3;
            for (int x = cx - reach; x <= cx + reach; x++)
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (!patches.TryGetValue(key, out var patch))
                    {
                        if (budget-- <= 0) continue;
                        patches[key] = patch = Grow(x, z);
                    }
                    if (patch.tufts.Length == 0 || !GeometryUtility.TestPlanesAABB(frustum, patch.bounds)) continue;
                    float far = Mathf.Sqrt(patch.bounds.SqrDistance(eye));
                    if (far > Reach) continue;
                    // Tufts are planted in random order, so leaving out the tail thins the patch evenly.
                    int count = Mathf.CeilToInt(patch.tufts.Length * Mathf.Clamp01((Reach - far) / (Reach * 0.6f)));
                    for (int i = 0; i < count; i++)
                    {
                        batch[filled++] = patch.tufts[i];
                        if (filled == Batch) Flush();
                    }
                }
            Flush();
        }

        void Flush()
        {
            if (filled > 0) Graphics.RenderMeshInstanced(look, tuft, 0, batch, filled);
            filled = 0;
        }

        /// <summary>Height and share of grass at a place, or null beyond the terrains.</summary>
        (float height, float grass)? Ground(float x, float z)
        {
            for (int i = 0; i < lands.Length; i++)
            {
                var data = lands[i].terrainData;
                var origin = lands[i].transform.position;
                float u = (x - origin.x) / data.size.x, v = (z - origin.z) / data.size.z;
                if (u <= 0 || v <= 0 || u >= 1 || v >= 1) continue;
                return (origin.y + data.GetInterpolatedHeight(u, v), covers[i][(int)(v * covers[i].GetLength(0)), (int)(u * covers[i].GetLength(1)), 0]);
            }
            return null;
        }

        Patch Grow(int x, int z)
        {
            var random = new System.Random(x * 7919 + z * 104729);
            float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var tufts = new List<Matrix4x4>();
            var bounds = new Bounds();
            int tries = Mathf.RoundToInt(Cell / Spacing * (Cell / Spacing));
            for (int i = 0; i < tries; i++)
            {
                float px = (x + (float)random.NextDouble()) * Cell, pz = (z + (float)random.NextDouble()) * Cell;
                if (Ground(px, pz) is not { } ground || Between(0.15f, 1.1f) > ground.grass) continue;
                var at = new Vector3(px, ground.height - 0.03f, pz);
                float clump = Mathf.PerlinNoise(px * 0.12f + 50, pz * 0.12f + 90);
                tufts.Add(Matrix4x4.TRS(at, Quaternion.Euler(0, Between(0, 360), 0), Vector3.one * (Between(0.55f, 0.95f) + clump * clump * 0.9f)));
                if (tufts.Count == 1) bounds = new Bounds(at, Vector3.one);
                else bounds.Encapsulate(at + Vector3.up);
            }
            return new Patch { tufts = tufts.ToArray(), bounds = bounds };
        }
    }
}
