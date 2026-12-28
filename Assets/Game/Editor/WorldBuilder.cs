using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Akik.EditorTools
{
    /// <summary>
    /// Lays out a compressed Galuh around its capital Kawali: x points east, z points north, one unit is a metre.
    /// From south to north: village, fields, moat and wall, capital, Surawisesa palace, Cangkuang and Astana Gede.
    /// West of the capital: the forbidden forest and Gua Akik. East of it, in WorldBuilder.Wetan.cs: Lembur Pasir, Ci Tanduy, Karang Kamulyan and the crater.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string ScenePath = "Assets/Scenes/Kawali.unity";
        const float West = -100, East = 100, South = -196, North = 212, ForestWest = -298, ForestSouth = -8, ForestNorth = 148, WetanEast = 332, WetanSouth = -34, WetanNorth = 164;

        static Transform world;
        static Random random;

        public static void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            random = new Random(1371);
            taken.Clear();
            world = new GameObject("Kawali").transform;

            Grounds();
            Kampung();
            Huma();
            Fortress();
            Capital();
            Palace();
            Rimba();
            Lake();
            AstanaGede();
            Wetan();
            Fields();
            Outskirts();
            Groves();
            Shores();
            Walls();
            var lands = Land.Finish(world);
            Land.Forest(world, random);
            Land.Open(lands[0], Rect.MinMaxRect(Mouth.x - 12, Mouth.y - 6.5f, Mouth.x - 2.6f, Mouth.y + 8.5f));
            Plant(lands);
            Segara();
            Physics.SyncTransforms();
            Cavern();
            var sun = Look(out var volume);
            Systems(sun, volume);
            Physics.SyncTransforms();
            Viewpoints();
            People();
            Shards();
            Fights();
            Fishing();
            Wildlife();
            BakeNavigation();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ---- Placement ------------------------------------------------------------------

        /// <summary>Exported models face -Z.</summary>
        public const float ModelTurn = 180;

        enum Solid { Mesh, Box, Trunk, None }

        /// <summary>Models with walls, which want level ground under them.</summary>
        static readonly string[] Built = { "Saung1", "Saung2", "Leuit", "Pendopo", "Candi", "Balai", "Baruga", "Kubo", "Bale", "Panggung", "Lawang" };

        /// <summary>Where things already stand: position and radius. Groves grow around them.</summary>
        static readonly List<Vector3> taken = new();

        /// <summary>Puts a model on the ground, or a height above it, with its front facing the given compass direction (0 north, 90 east).</summary>
        static GameObject Put(string model, float x, float z, float facing, Solid solid = Solid.Mesh, float y = 0, float scale = 1)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Model(model), world);
            go.transform.localScale *= scale;
            var bounds = Extent(go);
            taken.Add(new Vector3(x, solid == Solid.Trunk ? 1.6f : Mathf.Max(bounds.extents.x, bounds.extents.z), z));
            if (Array.IndexOf(Built, model) >= 0)
            {
                float reach = Mathf.Max(bounds.extents.x, bounds.extents.z);
                Land.Level(Rect.MinMaxRect(x - reach, z - reach, x + reach, z + reach), Land.At(x, z), 5);
                if (model != "Candi") Land.Tread(x - reach * 0.7f, z - reach * 0.7f, x + reach * 0.7f, z + reach * 0.7f, 1.8f);
            }
            if (solid == Solid.Trunk) Land.Shade(x, z, model.StartsWith("Palem") ? 1.5f : bounds.extents.x * 0.6f);
            y += Land.At(x, z);
            if (solid == Solid.Box)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(bounds.center);
                box.size = Abs(go.transform.InverseTransformVector(bounds.size));
            }
            if (solid == Solid.Trunk)
            {
                var trunk = new GameObject("Trunk").AddComponent<CapsuleCollider>();
                trunk.transform.SetParent(go.transform, true);
                trunk.radius = model switch { "Beringin" => 1.1f, "Saga" => 0.45f, _ => 0.3f };
                trunk.height = 5;
                trunk.center = Vector3.up * 2.5f;
            }
            if (solid == Solid.Mesh)
                foreach (var f in go.GetComponentsInChildren<MeshFilter>())
                    f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            if (model == "Panggung")
            {
                // Between the rails the legs stand open, so a hidden core carries the climber. The ladder leans on its own slab.
                Slab(go, new Vector3(-0.6f, -0.02f, 2.42f), new Vector3(3.54f, 3.18f, 4.8f), 0);
                Slab(go, new Vector3(1.87f, -0.09f, 2.92f), new Vector3(0.06f, 0.8f, 6.0f), 13.2f);
            }
            if (Cards.TryGetValue(model.TrimEnd('1', '2', '3'), out var card)) Thin(go, card, bounds);
            else if (!model.EndsWith("Gua")) Cull(go, bounds.size.y > 5 ? 0.02f : 0.012f);
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, facing + ModelTurn, 0) * go.transform.rotation);
            return go;
        }

        /// <summary>Trees that turn into a flat card with distance.</summary>
        static readonly Dictionary<string, string> Cards = new()
        {
            ["Pohon"] = "KartuPohon", ["Beringin"] = "KartuBeringin", ["Palem"] = "KartuPalem", ["Awi"] = "KartuAwi", ["Pisang"] = "KartuPisang",
            ["Gaharu"] = "KartuGaharu", ["Saga"] = "KartuSaga", ["Lembang"] = "KartuLembang",
        };

        static void Thin(GameObject go, string card, Bounds bounds)
        {
            // Metres at which the card takes over, seen through a 60 degree lens.
            float near = 24 + bounds.extents.x;
            var full = go.GetComponentsInChildren<Renderer>();
            var flat = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Model(card), go.transform);
            flat.transform.rotation = Prefabs.Model(card).transform.rotation;
            var cards = flat.GetComponentsInChildren<Renderer>();
            foreach (var r in cards)
            {
                r.sharedMaterial = Materials.Get("Rimba " + card);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(Mathf.Min(0.9f, size / (2 * near * 0.577f)), full), new LOD(0.015f, cards) });
            lod.RecalculateBounds();
        }

        static void Cull(GameObject go, float below)
        {
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(below, go.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
        }

        static Bounds Extent(GameObject go)
        {
            var parts = go.GetComponentsInChildren<Renderer>();
            var b = parts[0].bounds;
            foreach (var p in parts) b.Encapsulate(p.bounds);
            return b;
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A flat box with textures laid out in metres.</summary>
        static GameObject Slab(string name, float x0, float z0, float x1, float z1, float top, string material, float metresPerTile, bool collide = true, float thickness = 0.5f)
        {
            var size = new Vector3(x1 - x0, thickness, z1 - z0);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3((x0 + x1) / 2, top - thickness / 2, (z0 + z1) / 2);
            var mesh = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            mesh.name = name;
            var vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = Vector3.Scale(vertices[i], size);
                var n = mesh.normals[i];
                var w = vertices[i] + go.transform.position;
                uv[i] = (Mathf.Abs(n.y) > 0.5f ? new Vector2(w.x, w.z) : Mathf.Abs(n.x) > 0.5f ? new Vector2(w.z, w.y) : new Vector2(w.x, w.y)) / metresPerTile;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<Renderer>().sharedMaterial = Materials.Get(material);
            if (collide) go.GetComponent<BoxCollider>().size = size;
            else Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>Beams and boards gathered into one mesh, in metres around a corner point.</summary>
        class Timber
        {
            readonly List<CombineInstance> parts = new();
            readonly Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            public void Beam(Vector3 centre, Vector3 size, Quaternion turn = default)
            {
                var mesh = Object.Instantiate(cube);
                var normals = mesh.normals;
                // The grain runs along the longest side.
                int grain = size.x >= size.y && size.x >= size.z ? 0 : size.z >= size.y ? 2 : 1;
                float shift = (float)random.NextDouble();
                mesh.uv = mesh.vertices.Select((v, i) =>
                {
                    var at = Vector3.Scale(v, size);
                    int face = Mathf.Abs(normals[i].x) > 0.5f ? 0 : Mathf.Abs(normals[i].y) > 0.5f ? 1 : 2;
                    int across = face == grain ? (grain + 1) % 3 : 3 - face - grain;
                    int along = face == grain ? (grain + 2) % 3 : grain;
                    return new Vector2(at[across] + shift, at[along] + shift * 3);
                }).ToArray();
                parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(centre, turn == default ? Quaternion.identity : turn, size) });
            }

            public GameObject Raise(string name, string material, Vector3 at, float facing = 0)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.ToArray());
                mesh.RecalculateTangents();
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(world, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, facing, 0));
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<Renderer>().sharedMaterial = Materials.Get(material);
                return go;
            }
        }

        static void Solidify(GameObject go, Vector3 centre, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        /// <summary>A plank bridge or jetty with posts and a rail on both long sides.</summary>
        static void Deck(float x0, float z0, float x1, float z1, float top)
        {
            bool along = z1 - z0 > x1 - x0;
            float length = along ? z1 - z0 : x1 - x0, width = along ? x1 - x0 : z1 - z0;
            var wood = new Timber();
            for (float at = -length / 2; at < length / 2 - 0.1f; at += 0.3f)
                wood.Beam(new Vector3(Between(-0.04f, 0.04f), -0.04f + Between(-0.012f, 0.012f), at + 0.15f), new Vector3(width + Between(-0.1f, 0.12f), 0.08f, 0.275f), Quaternion.Euler(0, Between(-0.7f, 0.7f), 0));
            var posts = Mathf.Max(2, Mathf.RoundToInt(length / 1.9f));
            foreach (int side in new[] { -1, 1 })
            {
                float edge = side * (width / 2 - 0.1f);
                wood.Beam(new Vector3(edge, -0.2f, 0), new Vector3(0.18f, 0.24f, length));
                foreach (float height in new[] { 0.5f, 0.92f }) wood.Beam(new Vector3(edge, height, 0), new Vector3(0.07f, 0.09f, length), Quaternion.Euler(Between(-0.3f, 0.3f), 0, 0));
                for (int i = 0; i <= posts; i++)
                    wood.Beam(new Vector3(edge, -0.35f, Mathf.Lerp(-length / 2 + 0.12f, length / 2 - 0.12f, i / (float)posts)), new Vector3(0.15f, 2.8f, 0.15f), Quaternion.Euler(Between(-1.5f, 1.5f), Between(-6, 6), 0));
            }
            var go = wood.Raise("Jembatan", "Kayu", new Vector3((x0 + x1) / 2, top, (z0 + z1) / 2), along ? 0 : 90);
            Solidify(go, Vector3.down * 0.15f, new Vector3(width, 0.3f, length));
            foreach (int side in new[] { -1, 1 }) Solidify(go, new Vector3(side * (width / 2 - 0.1f), 0.45f, 0), new Vector3(0.12f, 1, length));
        }

        /// <summary>The timber head of a gate: lintel, crossbeams, and a thatched ridge roof. It rests on masonry at the given height.</summary>
        static void Regol(float x, float z, float width, float height, bool turned)
        {
            var wood = new Timber();
            foreach (int side in new[] { -1, 1 })
            {
                wood.Beam(new Vector3(0, 0.18f, side * 0.62f), new Vector3(width, 0.34f, 0.26f));
                wood.Beam(new Vector3(0, 1.02f, side * 1.05f), new Vector3(width + 0.7f, 0.18f, 0.18f));
                foreach (float at in new[] { -0.36f, -0.12f, 0.12f, 0.36f }) wood.Beam(new Vector3(at * width, 0.66f, side * 0.62f), new Vector3(0.2f, 0.75f, 0.2f));
            }
            for (float at = -0.45f; at < 0.5f; at += 0.15f) wood.Beam(new Vector3(at * width, 0.44f, 0), new Vector3(0.16f, 0.2f, 2.5f));
            wood.Beam(new Vector3(0, 2.02f, 0), new Vector3(width + 1, 0.16f, 0.16f));
            foreach (int end in new[] { -1, 1 })
                foreach (int side in new[] { -1, 1 })
                    wood.Beam(new Vector3(end * (width / 2 + 0.52f), 1.75f, side * 0.72f), new Vector3(0.08f, 0.2f, 2.2f), Quaternion.Euler(side * 36, 0, 0));
            var at0 = new Vector3(x, height, z);
            var go = wood.Raise("Regol", "Kayu", at0, turned ? 90 : 0);
            Solidify(go, Vector3.up * 1.1f, new Vector3(width, 2.2f, 1.6f));

            var thatch = new Timber();
            foreach (int side in new[] { -1, 1 })
                for (int layer = 0; layer < 3; layer++)
                    thatch.Beam(new Vector3(0, 1.98f - layer * 0.42f, side * (0.42f + layer * 0.58f)), new Vector3(width + 1.15f - layer * 0.04f, 0.17f, 0.98f), Quaternion.Euler(side * 32, 0, 0));
            thatch.Beam(new Vector3(0, 2.3f, 0), new Vector3(width + 1.2f, 0.16f, 0.5f));
            thatch.Raise("Atap regol", "Saung1__thatch", at0, turned ? 90 : 0);
        }

        static float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);

        // ---- Places ---------------------------------------------------------------------

        const float MoatSouth = -57, MoatNorth = -48, LakeWest = 30, LakeEast = 98, LakeSouth = 142, LakeNorth = 208;

        /// <summary>The lie of the land, with the moat and the lake dug out of it.</summary>
        static void Grounds()
        {
            Land.Begin();
            Land.Level(Rect.MinMaxRect(-4, -192, 4, 206), 0, 16);
            Land.Level(Rect.MinMaxRect(West - 6, MoatSouth - 3, East + 6, -40), 0);
            Land.Level(Rect.MinMaxRect(-34, -8, 34, 46), 0);
            Land.Level(Rect.MinMaxRect(-81, 71, 81, 133), 0);
            Land.Level(Rect.MinMaxRect(West - 4, -8, East + 4, 14), 0);
            Land.Level(Rect.MinMaxRect(Mouth.x - 14, Mouth.y - 15, Mouth.x + 13, Mouth.y + 15), 0);
            Land.Hill(Den, 22, 16);
            Land.Stream(Creek, 2.6f, 1.5f);
            for (int i = 1; i < Creek.Length; i++)
                Water(Mathf.Min(Creek[i - 1].x, Creek[i].x) - 3.4f, Creek[i - 1].y, Mathf.Max(Creek[i - 1].x, Creek[i].x) + 3.4f, Creek[i].y);
            Land.Stream(River, 4.6f, 2.2f);
            for (int i = 1; i < River.Length; i++)
                Water(River[i - 1].x, Mathf.Min(River[i - 1].y, River[i].y) - 5.6f, River[i].x, Mathf.Max(River[i - 1].y, River[i].y) + 5.6f);
            Land.Pool(Talaga, new Vector2(18, 27), 2.4f);
            Land.Stream(Outflow, 1.7f, 1.2f);
            Water(Talaga.x - 22, Talaga.y - 31, Talaga.x + 22, Talaga.y + 31);
            Land.Level(Rect.MinMaxRect(-58, 154, -18, 196), 0);
            Land.Level(Rect.MinMaxRect(LakeWest - 4, LakeSouth - 4, LakeEast + 4, LakeNorth), 0);
            Land.Dig(Rect.MinMaxRect(West - 10, MoatSouth, East + 10, MoatNorth), 1.5f, 0.15f);
            Land.Dig(Rect.MinMaxRect(LakeWest, LakeSouth, LakeEast, LakeNorth), 1.6f, 2.6f);
            Land.Raise(Rect.MinMaxRect(48, 156, 82, 194), 0.25f, 1.7f, 1.8f);
            Land.Raise(Rect.MinMaxRect(LakeWest - 3, 171, 51, 175), 0.12f, 1.5f, 0.3f);
            Land.Dig(Rect.MinMaxRect(-68, 88, -51, 116), 1.5f, 0.2f);
            Land.Raise(Rect.MinMaxRect(-63.4f, 98, -55, 106), 0, 1.2f, 0.1f);
            Water(-69, 87, -50, 117);
            Water(West - 12, MoatSouth - 1, East + 12, MoatNorth + 1);
            Water(LakeWest - 5, LakeSouth - 5, LakeEast + 6, LakeNorth + 5);

            Land.Tread(-3.2f, -190, 3.2f, MoatSouth);
            Land.Tread(-3.2f, MoatNorth, 3.2f, 98);
            Land.Tread(-3.2f, 130, 3.2f, 176);
            Land.Tread(-24, 170.5f, 0, 175.5f);
            Land.Tread(0, 170.5f, 64, 175);
            Land.Tread(-18, -164, 18, -154, 2);
            Land.Tread(-34, -161, -14, -157);
            Land.Tread(14, -161, 36, -157);
            Land.Tread(-34, -8, 34, 46, 2.5f);
            Land.Tread(West - 4, 3.6f, -30, 10.4f);
            Land.Tread(30, 3.6f, East + 18, 10.4f);
            foreach (int side in new[] { -1, 1 })
                foreach (float lane in new[] { 53.5f, 83.5f }) Land.Tread(side * lane - 1.8f, -36, side * lane + 1.8f, 54);
            Land.Tread(19, 8, 32, 44, 1.6f);
            Land.Tread(13, 109, 46, 114);
            Land.Tread(-51, 109, -13, 114);
            Land.Tread(-52, 78, -47, 126, 1.6f);
            Land.Tread(49, 86, 74, 108, 2.5f);
            WetanGrounds();
            Land.Trail(Path, 1.5f);
            Land.Trail(LakePath, 1.1f);
            Land.Trail(new Vector2[] { new(-3, -118), new(-12, -119), new(-18.8f, -115) }, 0.9f);
            Land.Tread(Mouth.x - 14, Mouth.y - 5, Mouth.x + 9, Mouth.y + 6, 2);
            Land.Tread(-13, 80, 13, 96, 2.5f);
            Land.Tread(-58, 154, -18, 196, 4);
        }

        static void Water(float x0, float z0, float x1, float z1, string material = "Air") =>
            Slab("Air", x0, z0, x1, z1, Land.Water, material, 6, false, 0.05f).AddComponent<Waters>().area = Rect.MinMaxRect(x0, z0, x1, z1);

        /// <summary>Under water, or so close to it that a trunk would stand in it.</summary>
        static bool Wet(float x, float z) => Land.At(x, z) < Land.Water + 0.35f;

        /// <summary>A plant that keeps out of the water.</summary>
        static void Grow(string model, float x, float z, Solid solid, float scale)
        {
            if (!Wet(x, z)) Put(model, x, z, Between(0, 360), solid, 0, scale);
        }

        /// <summary>A dugout lying in the water.</summary>
        static void Moor(float x, float z, float facing) => Put("Parahu", x, z, facing, Solid.Mesh, Land.Water - 0.16f - Land.At(x, z));

        /// <summary>Cattails in the shallows and lotus further out, in clumps, clear of the jetties.</summary>
        static void Shores()
        {
            foreach (var (area, reeds, lotus) in new[]
            {
                (Rect.MinMaxRect(Talaga.x - 22, Talaga.y - 31, Talaga.x + 22, Talaga.y + 31), 95, 34),
                (Rect.MinMaxRect(-100, -116, 100, -92), 120, 14),
                (Rect.MinMaxRect(LakeWest - 3, LakeSouth - 3, LakeEast, LakeNorth), 90, 26),
                (Rect.MinMaxRect(196, -32, 224, 118), 80, 0),
            })
            {
                float clumps = Between(0, 90);
                bool Take(float low, float high, out float x, out float z)
                {
                    for (int tries = 0; tries < 400; tries++)
                    {
                        x = Between(area.xMin, area.xMax);
                        z = Between(area.yMin, area.yMax);
                        float ground = Land.At(x, z), px = x, pz = z;
                        if (ground < low || ground > high || Mathf.PerlinNoise(x / 7 + clumps, z / 7) < 0.46f || Mathf.Abs(x) < 6) continue;
                        if (!taken.Exists(t => t.y > 1 && Vector2.Distance(new Vector2(t.x, t.z), new Vector2(px, pz)) < 1.2f) && !Jetties.Any(j => j.Contains(new Vector2(px, pz)))) return true;
                    }
                    x = z = 0;
                    return false;
                }
                for (int i = 0; i < reeds; i++)
                    if (Take(-1.15f, -0.5f, out float x, out float z)) Put("Lembang", x, z, Between(0, 360), Solid.None, 0, Between(0.7f, 1.15f));
                for (int i = 0; i < lotus; i++)
                    if (Take(Land.Bed - 0.1f, -1.25f, out float x, out float z)) Put("Teratai", x, z, Between(0, 360), Solid.None, Land.Water - 0.1f - Land.At(x, z), Between(0.7f, 1.2f));
            }
        }

        /// <summary>Jetties and the water a line is cast into.</summary>
        static readonly Rect[] Jetties =
            { Rect.MinMaxRect(-24, -117, -15, -99), Rect.MinMaxRect(-131, 81, -119, 107), Rect.MinMaxRect(25, 154, 46, 165), Rect.MinMaxRect(33, -112, 41, -100), Rect.MinMaxRect(196, 2, 216, 21) };

        // The forbidden forest: the way in from the west gate, the stream it crosses, and the hill with the cave.
        static readonly Vector2[] Path = { new(-100, 7), new(-118, 7), new(-135, 30), new(-160, 48), new(-185, 66), new(-208, 80) };
        static readonly Vector2[] Creek =
            { new(-152, -34), new(-156, -14), new(-151, 4), new(-157, 20), new(-161, 34), new(-160, 60), new(-154, 76), new(-157, 94), new(-164, 112), new(-159, 132), new(-163, 156), new(-160, 172) };
        /// <summary>Ci Muntur, which comes out of the western hills and crosses the fields below the village bridge.</summary>
        static readonly Vector2[] River =
            { new(-140, -90), new(-122, -93), new(-104, -97), new(-80, -104), new(-55, -101), new(-30, -106), new(-8, -107), new(8, -107), new(30, -105), new(55, -109), new(80, -103), new(104, -108), new(122, -103), new(140, -106) };
        /// <summary>The forest lake, its way out to the stream, and the trail that leads to it.</summary>
        static readonly Vector2 Talaga = new(-127, 112);
        static readonly Vector2[] Outflow = { new(-138, 103), new(-148, 98), new(-157, 94) }, LakePath = { new(-135, 30), new(-137.5f, 52), new(-131, 70), new(-127, 86) };
        static readonly Vector2 Mouth = new(-214, 80);
        static readonly Rect Den = Rect.MinMaxRect(-286, 28, -217, 122);

        /// <summary>The village where the story opens. Stilt houses stand about 6 m tall with floors 2 m off the ground.</summary>
        static void Kampung()
        {
            foreach (var (model, x, z, facing) in new[]
            {
                ("Saung1", -14f, -178f, 90f), ("Saung2", -15f, -142f, 90f), ("Saung1", -14f, -126f, 90f),
                ("Saung2", 15f, -176f, 270f), ("Saung1", 14f, -142f, 270f), ("Saung2", 15f, -125f, 270f),
                ("Saung2", -34f, -170f, 90f), ("Saung1", -33f, -150f, 180f), ("Saung1", 34f, -168f, 270f), ("Saung2", 35f, -148f, 180f),
                ("Kubo", -52f, -178f, 60f), ("Kubo", 56f, -176f, 300f), ("Kubo", -31f, -186f, 20f), ("Kubo", 50f, -140f, 250f), ("Kubo", -58f, -128f, 120f), ("Bale", 25.5f, -185f, 0f), ("Bale", -25f, -127f, 180f),
                ("Panggung", 10.5f, -96f, 180f), ("Panggung", 64f, -156f, 270f),
            }) Put(model, x, z, facing);
            for (int i = 0; i < 4; i++) Put("Leuit", -46 + i * 6.5f, -126, 180);
            for (int i = 0; i < 3; i++) Put("Leuit", 34 + i * 6.5f, -126, 180);
            Put("Pedati", 7.5f, -134, 20, Solid.Box);
            Put("Munding", -46, -148, 130, Solid.Box);
            Put("Munding", -51, -152, 200, Solid.Box);
            Put("Peti", 8, -163, 15, Solid.Box);
            Put("Peti", 9.4f, -162.4f, 70, Solid.Box);
            foreach (var (x, z) in new[] { (-24f, -166f), (26f, -150f), (-24f, -134f), (46f, -160f), (-60f, -150f) }) Put("Pohon", x, z, Between(0, 360), Solid.Trunk, 0, 0.85f);
            foreach (var (x, z) in new[] { (-20f, -184f), (-22f, -181f), (22f, -183f), (-41f, -164f), (-39f, -161f), (42f, -174f), (44f, -171f), (21f, -133f), (-22f, -121f) })
                Put("Pisang", x, z, Between(0, 360), Solid.Trunk, 0, Between(0.7f, 1.1f));
            Fence(-8.5f, -186, -8.5f, -168);
            Fence(8.5f, -186, 8.5f, -170);
            Fence(-8.5f, -152, -8.5f, -146);
            Fence(8.5f, -150, 8.5f, -138);
            Fence(-60, -156, -42, -156);
            Fence(-60, -143, -42, -143);
            Fence(-60, -155.5f, -60, -144);
            Household(-10.4f, -172);
            Household(10.6f, -171);
            Household(-10.4f, -139);
            Household(10.4f, -145);
            Household(-28, -145);
            Household(29, -163);
            foreach (var (x, z) in new[] { (-14f, -178f), (15f, -142f), (-34f, -170f), (35f, -148f) }) Smoke(x, z, 6.2f);
            foreach (var (x, z) in new[] { (-9f, -163f), (-12f, -160f), (10f, -158f), (11.5f, -155f), (-28f, -158f), (28f, -153f), (-10f, -133f) }) Hen(x, z);
        }

        static void Fence(float x0, float z0, float x1, float z1)
        {
            const float length = 3.1f;
            var way = new Vector2(x1 - x0, z1 - z0);
            int count = Mathf.Max(1, Mathf.RoundToInt(way.magnitude / length));
            for (int i = 0; i < count; i++)
            {
                var at = new Vector2(x0, z0) + way * ((i + 0.5f) / count);
                Put("Pagar", at.x, at.y, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg + 90, Solid.Box);
            }
        }

        /// <summary>
        /// A tall bamboo pole with a long cloth that hangs from its bowed tip and moves in the wind.
        /// </summary>
        static void Umbul(float x, float z, string cloth)
        {
            const int steps = 14;
            const float tall = 6.4f;
            Vector3 Pole(float t) => new(1.1f * t * t * t, tall * t, 0);
            GameObject Piece(string name, string material, Vector3[] vertices, List<int> triangles)
            {
                var mesh = new Mesh { name = name, vertices = vertices, uv = vertices.Select(v => new Vector2(v.x, v.y)).ToArray(), triangles = triangles.ToArray() };
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(world, false);
                go.transform.position = new Vector3(x, Land.At(x, z), z);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<Renderer>().sharedMaterial = Materials.Get(material);
                return go;
            }
            var ring = new List<Vector3>();
            var skin = new List<int>();
            for (int i = 0; i <= steps; i++)
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 72 * Mathf.Deg2Rad, thick = Mathf.Lerp(0.05f, 0.015f, i / (float)steps);
                    ring.Add(Pole(i / (float)steps) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * thick);
                    if (i == steps) continue;
                    int b = i * 5 + k, next = i * 5 + (k + 1) % 5;
                    skin.AddRange(new[] { b, b + 5, next, next, b + 5, next + 5 });
                }
            var cloths = new List<Vector3>();
            var weave = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(0.24f, 0.99f, i / (float)steps);
                var edge = Pole(t);
                cloths.Add(edge + Vector3.right * 0.03f);
                cloths.Add(edge + new Vector3(Mathf.Lerp(0.2f, 0.62f, t), -0.12f, 0));
                if (i < steps) weave.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            }
            var turn = Quaternion.Euler(0, Between(-25, 25), 0);
            var pole = Piece("Tihang", "Kayu", ring.ToArray(), skin);
            var flag = Piece("Umbul", cloth, cloths.ToArray(), weave);
            foreach (var go in new[] { pole, flag })
            {
                go.transform.rotation = turn;
                Cull(go, 0.012f);
            }
            taken.Add(new Vector3(x, 1.2f, z));
        }

        /// <summary>Water jars and a rice basket by a doorstep.</summary>
        static void Household(float x, float z)
        {
            Put("Kendi", x, z, Between(0, 360), Solid.Box, 0, 1.15f);
            Put("Kendi", x + 0.62f, z + 0.2f, Between(0, 360), Solid.Box, 0, 0.85f);
            Put("Bakul", x + 0.25f, z + 0.95f, Between(0, 360), Solid.Box, 0, 1.2f);
        }

        /// <summary>Hearth smoke seeping out of a thatched roof, or in a larger size the steam of a crater or a waterfall.</summary>
        static void Smoke(float x, float z, float height, float size = 1)
        {
            var go = new GameObject("Haseup");
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(x, Land.At(x, z) + height, z);
            var p = go.AddComponent<ParticleSystem>();
            var main = p.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6, 9);
            main.startSpeed = 0.7f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f * size, 1.5f * size);
            main.startColor = Palette.Cream.Alpha(0.13f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            main.maxParticles = 40;
            main.prewarm = true;
            var emission = p.emission;
            emission.rateOverTime = 3.5f;
            var shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9;
            shape.radius = 0.5f * size;
            shape.rotation = new Vector3(-90, 0, 0);
            var drift = p.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(0.45f);
            drift.y = new ParticleSystem.MinMaxCurve(0.1f);
            drift.z = new ParticleSystem.MinMaxCurve(0.2f);
            var growth = p.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 3));
            var fade = p.colorOverLifetime;
            fade.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            fade.color = ramp;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Materials.Get("Particle");
        }

        static void Hen(float x, float z)
        {
            var frames = Prefabs.Model("Hayam").GetComponentsInChildren<MeshFilter>().OrderBy(f => f.name).ToArray();
            var hen = new GameObject("Hayam").AddComponent<Hen>();
            hen.transform.SetParent(world, false);
            hen.transform.SetPositionAndRotation(new Vector3(x, Land.At(x, z), z), Quaternion.Euler(0, Between(0, 360), 0));
            var body = Object.Instantiate(frames[0].gameObject, hen.transform, false);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0, ModelTurn, 0) * frames[0].transform.localRotation);
            hen.body = body.GetComponent<MeshFilter>();
            hen.frames = frames.Select(f => f.sharedMesh).ToArray();
            Cull(hen.gameObject, 0.01f);
        }

        /// <summary>Dry rice ready to cut on both sides of the village.</summary>
        static void Fields()
        {
            foreach (var (x0, z0, x1, z1) in new[] { (-93f, -176f, -68f, -134f), (68f, -174f, 93f, -138f), (104f, 26f, 117f, 66f) })
            {
                Land.Tread(x0 - 1.5f, z0 - 1.5f, x1 + 1.5f, z1 + 1.5f, 1.5f);
                var stalk = Prefabs.Model("KartuJukut").GetComponentInChildren<MeshFilter>();
                var rows = new List<CombineInstance>();
                for (float x = x0; x < x1; x += 0.75f)
                    for (float z = z0; z < z1; z += 0.55f)
                    {
                        // Every few metres a footpath, and a strip that is already cut.
                        if (Mathf.Repeat(x - x0, 9) > 7.6f || z > z0 + 14 && z < z0 + 19) continue;
                        float px = x + Between(-0.12f, 0.12f), pz = z + Between(-0.12f, 0.12f);
                        rows.Add(new CombineInstance
                        {
                            mesh = stalk.sharedMesh,
                            transform = Matrix4x4.TRS(new Vector3(px, Land.At(px, pz) - 0.02f, pz), Quaternion.Euler(0, Between(0, 360), 0), Vector3.one * Between(1.5f, 2.1f)) * stalk.transform.localToWorldMatrix,
                        });
                    }
                var mesh = new Mesh { name = "Pare", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(rows.ToArray(), true, true);
                var go = new GameObject("Pare", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(world, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<Renderer>().sharedMaterial = Materials.Get("Padi");
                go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Grass, rocks and drifting motes over the finished ground.</summary>
        static void Plant(Terrain[] lands)
        {
            var meadow = new GameObject("Jukut").AddComponent<Meadow>();
            meadow.lands = lands;
            meadow.tuft = Upright(Prefabs.Model("KartuJukut").GetComponentInChildren<MeshFilter>());
            meadow.material = Materials.Get("Rumput");
            for (int i = 0; i < 130; i++)
            {
                float x = Between(-97, 97), z = Between(-190, 206);
                if (Mathf.Abs(x) < 7 || Wet(x, z) || Physics.CheckSphere(new Vector3(x, 2.5f, z), 2, Layers.World)) continue;
                float size = Mathf.Pow((float)random.NextDouble(), 2.5f) * 2.1f + 0.35f;
                Put("Batu" + (1 + i % 3), x, z, Between(0, 360), size > 0.9f ? Solid.Mesh : Solid.None, -0.16f * size, size);
            }
        }

        /// <summary>The meadow draws the bare mesh, so the turn from the model file goes into the vertices.</summary>
        static Mesh Upright(MeshFilter source)
        {
            const string path = "Assets/Game/Prefabs/Jukut.asset";
            var mesh = new Mesh { name = "Jukut" };
            mesh.CombineMeshes(new[] { new CombineInstance { mesh = source.sharedMesh, transform = source.transform.localToWorldMatrix } });
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Swidden fields between the village and the capital: tall grass, bamboo and a watch hut.</summary>
        static void Huma()
        {
            Hide(-14, -92, 7, 5);
            Hide(12, -86, 7, 5);
            Hide(-26, -78, 8, 5);
            Hide(33, -76, 7, 5);
            Hide(-11, -115.5f, 7, 4);
            Hide(14, -115.5f, 6, 4);
            Deck(-3.2f, -112.9f, 3.2f, -101.1f, 0.1f);
            Deck(-20, -115.4f, -17.6f, -107.6f, 0.12f);
            Moor(-22.4f, -109.6f, 12);
            Moor(29, -102.6f, 80);
            Scaffold(24, -94, 1);
            Hide(-13, -63, 8, 4);
            Hide(12, -63, 8, 4);
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 12; i++) Grow("Awi", side * Between(44, 92), Between(-112, -62), Solid.Trunk, Between(0.8f, 1.2f));
        }

        /// <summary>The moat and wall that the Kawali inscription credits to Prabu Raja Wastu.</summary>
        static void Fortress()
        {
            Deck(-3.2f, MoatSouth - 0.6f, 3.2f, MoatNorth + 0.6f, 0.1f);
            foreach (int side in new[] { -1, 1 })
            {
                Kuta(side > 0 ? 4 : West, -46, side > 0 ? East : -4, -43.8f, 3.2f);
                Kuta(side > 0 ? 3.6f : -5.4f, -46.4f, side > 0 ? 5.4f : -3.6f, -43.4f, 4.6f);
            }
            Regol(0, -44.9f, 11.6f, 4.6f, false);
            Scaffold(-26, -41.5f, 2);
            Hide(-14, -38, 7, 4);
            Hide(18, -37, 7, 4);
        }

        /// <summary>A stone wall with a foot, a coping that throws a shadow, and a pilaster every few metres.</summary>
        static void Kuta(float x0, float z0, float x1, float z1, float top)
        {
            Slab("Kuta", x0, z0, x1, z1, top, "Kuta", 3, true, top + 1);
            void Ledge(float grow, float at, float thickness) => Slab("Lis", x0 - grow, z0 - grow, x1 + grow, z1 + grow, at, "Kuta", 3, false, thickness);
            Ledge(0.14f, 0.45f, 1.2f);
            Ledge(0.13f, top + 0.06f, 0.2f);
            Ledge(0.05f, top - 0.2f, 0.12f);
            bool along = x1 - x0 > z1 - z0;
            float length = along ? x1 - x0 : z1 - z0;
            for (float at = 4; at < length - 3; at += 7.5f)
            {
                float x = along ? x0 + at : x0, z = along ? z0 : z0 + at;
                Slab("Pilar", x - (along ? 0 : 0.12f), z - (along ? 0.12f : 0), along ? x + 0.9f : x1 + 0.12f, along ? z1 + 0.12f : z + 0.9f, top + 0.3f, "Kuta", 3, false, top + 1);
            }
        }

        /// <summary>The capital: an open yard under a banyan, traders' carts, houses on both sides.</summary>
        static void Capital()
        {
            Put("Beringin", -19, 22, 0, Solid.Trunk);
            Put("Pedati", 16, 34, 250, Solid.Box);
            Put("Pedati", 23, 6, 110, Solid.Box);
            Put("Munding", 12.5f, 36.5f, 250, Solid.Box);
            foreach (var (x, z) in new[] { (19f, 30f), (20.5f, 31f), (27f, 8f), (-26f, 2f), (-27f, 3.6f) }) Put("Peti", x, z, Between(0, 90), Solid.Box);
            foreach (int side in new[] { -1, 1 })
            {
                Quarter(side);
                for (int i = 0; i < 2; i++) Put("Leuit", side * (24 + i * 6), 60, 180);
            }
            foreach (var (x, z) in new[] { (17.5f, 28.4f), (25f, 9.6f), (-24.4f, 3), (36, -20), (-36, 12) }) Household(x, z);
            foreach (int side in new[] { -1, 1 })
            {
                Fence(side * 36.5f, -30, side * 36.5f, -10);
                Fence(side * 36.5f, 20, side * 36.5f, 44);
                Smoke(side * 44, 12, 6.2f);
                for (int i = 0; i < 4; i++) Put("Pisang", side * Between(50, 60), -34 + i * 24, Between(0, 360), Solid.Trunk, 0, Between(0.8f, 1.1f));
            }
            foreach (var (x, z) in new[] { (-14f, 6f), (-12f, 9f), (18f, 26f), (27f, 14f) }) Hen(x, z);
            Hide(-8, 58, 6, 4);
            Hide(31, 50, 6, 5);
            Hide(-30, 34, 5, 6);
            Market();
            Put("Lawang", 0, -15, 0);
            Put("Bale", -28.5f, -17, 90);
            Put("Bale", 30.5f, -21, 270);
            Put("Panggung", -88, -37.5f, 0);
            Put("Panggung", 88, -37.5f, 0);
            Put("Panggung", 52, -38, 0);
            Put("Panggung", -94, 14.5f, 90);
            Put("Saga", 31.5f, 2.6f, 60, Solid.Trunk, 0, 0.62f);
            Put("Saga", -30, 44, 200, Solid.Trunk, 0, 0.7f);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float z in new[] { -36f, -8f, 46f, 54f, 62f, 68f }) Umbul(side * 4.6f, z, side < 0 ? "Umbul maroon" : "Umbul kuning");
                Torch(side * 4.4f, -11);
                Torch(side * 4.4f, 50);
            }
            // The city's west wall, open where the road leaves for the forest.
            Kuta(-101.2f, -46, -99, 3.2f, 3.2f);
            Kuta(-101.2f, 10.8f, -99, 72, 3.2f);
            Kuta(-101.8f, 1.6f, -98.4f, 3.4f, 4.6f);
            Kuta(-101.8f, 10.6f, -98.4f, 12.4f, 4.6f);
            Regol(-100.1f, 7, 11.6f, 4.6f, true);
        }

        /// <summary>Four rows of houses along two lanes, with gardens where a plot stands empty.</summary>
        static void Quarter(int side)
        {
            var rows = new[] { -30f, -15f, 20f, 34f, 48f };
            var columns = new[] { 44f, 63f, 75f, 92f };
            for (int c = 0; c < columns.Length; c++)
                for (int r = 0; r < rows.Length; r++)
                {
                    float x = side * columns[c], z = rows[r];
                    // Fronts look onto the lane beside them.
                    float facing = side * (c == 2 ? 90 : -90);
                    if ((c * 5 + r * 3 + side) % 7 == 0)
                    {
                        Put(r % 2 == 0 ? "Pohon" : "Palem" + (1 + c % 3), x, z, Between(0, 360), Solid.Trunk, 0, 0.85f);
                        for (int i = 0; i < 3; i++) Put("Pisang", x + Between(-4, 4), z + Between(-4, 4), Between(0, 360), Solid.Trunk, 0, Between(0.7f, 1.1f));
                        continue;
                    }
                    Put(((c + r) % 3) switch { 0 => "Saung2", 1 => "Saung1", _ => "Kubo" }, x, z, facing);
                    if ((c + r) % 3 == 0) Smoke(x, z, 6.2f);
                    if ((c * 3 + r) % 4 == 1) Household(x - side * 5.6f, z + 3.4f);
                }
            for (float z = -26; z < 52; z += 19.5f)
                foreach (float lane in new[] { 53.5f, 83.5f }) Torch(side * lane + 2.6f, z);
            foreach (float x in new[] { 40f, 57f, 70f, 87f }) Torch(side * x, x % 2 == 0 ? 3 : 11);
        }

        /// <summary>A market lane of stalls east of the banyan, and the smith at its southern end.</summary>
        static void Market()
        {
            foreach (var (model, x, z, facing) in new[]
            {
                ("Lapak1", 20.8f, 15f, 90f), ("Lapak3", 20.8f, 21f, 90f), ("Lapak2", 20.8f, 39.5f, 90f),
                ("Lapak2", 29.6f, 13.4f, 270f), ("Lapak1", 29.6f, 18.6f, 270f), ("Lapak3", 29.6f, 25, 270f), ("Lapak1", 29.6f, 31.4f, 270f), ("Lapak3", 29.6f, 38, 270f),
            }) Put(model, x, z, facing);
            Put("Lapak2", 30.6f, -6, 270);
            Put("Paron", 27.4f, -6.6f, 20, Solid.Box);
            Put("Peti", 29.6f, -3.4f, 30, Solid.Box);
            foreach (var (x, z) in new[] { (23.6f, 11.5f), (27, 35f), (23.4f, 42.6f), (25.6f, -3f) }) Torch(x, z);
        }

        static GameObject Torch(float x, float z)
        {
            var torch = Put("Obor", x, z, Between(0, 360), Solid.None);
            Fire(torch.transform.position + Vector3.up * 1.72f, torch.transform);
            return torch;
        }

        /// <summary>A small flame. Only the ones in the cave cast light.</summary>
        static void Fire(Vector3 at, Transform parent)
        {
            var go = new GameObject("Seuneu");
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            var p = go.AddComponent<ParticleSystem>();
            var main = p.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = 0.75f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.3f);
            main.startColor = new Color(1, 0.48f, 0.13f, 0.55f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            main.maxParticles = 14;
            main.scalingMode = ParticleSystemScalingMode.Local;
            var emission = p.emission;
            emission.rateOverTime = 16;
            var shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(-90, 0, 0);
            var shrink = p.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.15f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Materials.Get("Particle");
        }

        /// <summary>
        /// Surawisesa: three walled courts. The audience hall, 18 m of timber roofed with palm fibre, stands in the middle one;
        /// a water garden lies to the west and the soldiers' court to the east.
        /// </summary>
        static void Palace()
        {
            foreach (int side in new[] { -1, 1 })
            {
                Kuta(side > 0 ? 3.6f : -80, 72, side > 0 ? 80 : -3.6f, 73.6f, 2.8f);
                Kuta(side > 0 ? 4 : -80, 130.4f, side > 0 ? 80 : -4, 132, 2.8f);
                Kuta(side > 0 ? 78.4f : -80, 73.6f, side > 0 ? 80 : -78.4f, 130.4f, 2.8f);
                foreach (var (from, to) in new[] { (73.6f, 107.6f), (115.4f, 130.4f) })
                    Kuta(side > 0 ? 44.4f : -46, from, side > 0 ? 46 : -44.4f, to, 2.8f);
                Regol(side * 45.2f, 111.5f, 9, 3.2f, true);
                Torch(side * 43.6f, 106.4f);
                Torch(side * 5.4f, 70.6f);
                Put("Saung2", side * 34, 98, side * -90);
                Put("Pohon", side * 36, 80, Between(0, 360), Solid.Trunk, 0, 0.8f);
                Put("Leuit", side * 38, 122, side * -90);
            }
            Put("Pendopo", 0, 108, 180);
            Hide(-20, 82, 7, 5);
            Hide(20, 86, 7, 5);
            Hide(-21, 110, 5, 7);
            Hide(21, 116, 5, 7);
            Put("Gapura", 0, 72.8f, 180);
            foreach (int side in new[] { -1, 1 })
            {
                Statue(side * 5.6f, 69.4f, 180);
                Statue(side * 13.5f, 98.6f, 180);
                Put("Panggung", side * 74, 126, side * -90);
                foreach (float z in new[] { 76f, 84f, 92f }) Umbul(side * 5.4f, z, side < 0 ? "Umbul kuning" : "Umbul maroon");
            }

            // The water garden.
            Put("Balai", -59.2f, 102, 90);
            Deck(-55.6f, 101, -50, 103, 0.12f);
            Put("Saung2", -71, 80.5f, 0);
            Put("Saung1", -71, 123.5f, 180);
            foreach (var (x, z) in new[] { (-49f, 82f), (-73f, 95f), (-73.5f, 108f), (-49f, 122f), (-54f, 80f) }) Put(x < -70 ? "Palem2" : "Pohon", x, z, Between(0, 360), Solid.Trunk, 0, 0.75f);
            foreach (var (x, z) in new[] { (-55f, 121f), (-58f, 123f), (-60f, 82f) }) Put("Pisang", x, z, Between(0, 360), Solid.Trunk);
            Hide(-49.5f, 91, 4, 6);
            foreach (var (x, z) in new[] { (-50f, 100f), (-50f, 104f), (-56f, 99.4f), (-56f, 104.6f) }) Torch(x, z);

            // The soldiers' court: a stilt hall, a barrack and a training yard.
            Put("Baruga", 68, 119, 180);
            Put("Saung2", 73, 80, 270);
            Put("Saung1", 58, 79.5f, 0);
            foreach (var (x, z) in new[] { (53f, 92f), (53f, 97f), (53f, 102f) }) Put("Jerami", x, z, Between(0, 360), Solid.Box, 0, 0.8f);
            foreach (var (x, z) in new[] { (74f, 92f), (74.6f, 93.3f), (73.6f, 94.4f) }) Put("Peti", x, z, Between(0, 90), Solid.Box);
            foreach (var (x, z) in new[] { (50f, 88f), (74f, 106f), (50f, 106f) }) Torch(x, z);
            Put("Paron", 71, 97, 60, Solid.Box);
            Put("Pohon", 51, 124, 80, Solid.Trunk, 0, 0.85f);
            Hide(50, 119, 5, 5);
        }

        /// <summary>The forbidden forest between the west gate and the cave.</summary>
        static void Rimba()
        {
            bool Free(float x, float z, float room) =>
                Land.Away(Path, x, z) > room + 1.8f && Land.Away(LakePath, x, z) > room + 1.4f && Land.Away(Creek, x, z) > 4.5f && Land.Away(Outflow, x, z) > 3.2f && !Wet(x, z) && Vector2.Distance(new Vector2(x, z), Mouth) > 17 && Mathf.Abs(x + 172) + Mathf.Abs(z - 47) > 12;
            string[] kinds = { "Pohon", "Awi", "Gaharu", "Beringin", "Palem1", "Saga", "Gaharu", "Pisang", "Palem3", "Pohon", "Gaharu", "Saga" };
            var stand = new List<Vector2>();
            for (int i = 0; i < 5000 && stand.Count < 620; i++)
            {
                float x = Between(ForestWest, West - 6), z = Between(ForestSouth, ForestNorth);
                string kind = kinds[random.Next(kinds.Length)];
                float room = kind == "Beringin" ? 5 : kind == "Saga" ? 2.4f : 1.4f, apart = kind == "Pisang" || kind == "Awi" ? 3 : 4.6f;
                if (!Free(x, z, room) || stand.Exists(s => Vector2.Distance(s, new Vector2(x, z)) < apart)) continue;
                stand.Add(new Vector2(x, z));
                Put(kind, x, z, Between(0, 360), Solid.Trunk, -0.15f, Between(0.9f, 1.7f) * (kind is "Beringin" ? 0.75f : kind is "Saga" or "Gaharu" ? 0.72f : 1));
            }
            for (int i = 0; i < 800; i++)
            {
                float x = Between(-290, West - 5), z = Between(ForestSouth, ForestNorth);
                if (!Free(x, z, 0.4f) || Den.Contains(new Vector2(x, z))) continue;
                Put(i % 3 == 0 ? "Semak" : "Pakis", x, z, Between(0, 360), Solid.None, 0, Between(0.8f, 1.5f));
            }
            foreach (var (model, x, z, facing) in new[]
            {
                ("Akar", -122f, 14f, 40f), ("Akar", -140f, 26f, 200f), ("Akar", -168f, 60f, 120f), ("Akar", -193f, 62f, 300f), ("Akar", -205f, 92f, 20f), ("Akar", -204f, 68f, 150f),
                ("Kayu", -128f, 27f, 70f), ("Kayu", -146f, 34f, 160f), ("Kayu", -178f, 70f, 25f), ("Kayu", -199f, 84f, 100f), ("Kayu", -112f, 2f, 130f),
            }) Put(model, x, z, facing, model == "Kayu" ? Solid.Box : Solid.None, -0.12f);
            for (int i = 0; i < 46; i++)
            {
                float x = Between(-215, West - 5), z = Between(ForestSouth, ForestNorth), size = Between(0.5f, 2.2f);
                if (Free(x, z, 1.5f)) Put("Batu" + (1 + i % 3), x, z, Between(0, 360), Solid.Mesh, -0.2f * size, size);
            }
            Deck(-164.5f, 46.6f, -155.5f, 49.8f, 0.12f);
            Scaffold(-172, 46, 1);
            Deck(-128.4f, 83, -125.6f, 93.5f, 0.12f);
            Moor(-122.6f, 90, 8);
            Hide(-141.5f, 88, 5, 5);
            Hide(-109.5f, 92, 5, 6);
            foreach (var (x, z) in new[] { (-124f, 20f), (-141f, 40f), (-150f, 36f), (-176f, 66f), (-187f, 60f), (-199f, 70f) }) Hide(x, z, 6, 5);
            Statue(-129, 32, 130);
            Statue(-183.5f, 70.5f, 160);
            // The apprentices' camp, left in a hurry.
            foreach (var (x, z) in new[] { (-196f, 81f), (-195f, 82.4f) }) Put("Peti", x, z, Between(0, 90), Solid.Box);
            Household(-198.5f, 88);
            foreach (var (x, z) in new[] { (-103.5f, 2.4f), (-103.5f, 11.6f), (-153.6f, 45.4f), (-166f, 51.6f), (-206f, 74.6f), (-205.6f, 86f) }) Torch(x, z);
            Put("MulutGua", Mouth.x, Mouth.y, 0);
            Put("Gua", Mouth.x, Mouth.y, 0);
            foreach (var r in GameObject.Find("Gua").GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.TwoSided;
            var cave = new GameObject("Gua Akik").AddComponent<Cave>();
            cave.transform.SetParent(world, false);
            cave.transform.position = new Vector3(Mouth.x, 0, Mouth.y);
        }

        /// <summary>Dresses the cave: stone teeth, crystals and torches. Runs once the rock can be hit by a ray.</summary>
        static void Cavern()
        {
            foreach (var (x, z, size) in new[]
            {
                (-257f, 101f, 0.9f), (-243.5f, 103f, 0.7f), (-256.5f, 92.5f, 0.6f), (-248f, 104.5f, 1.05f), (-241.5f, 90f, 0.5f),
                (-248.5f, 60f, 1.1f), (-247.5f, 48f, 0.9f), (-268.5f, 53f, 1.2f), (-267f, 62.5f, 0.8f), (-252f, 43.5f, 0.75f), (-265f, 44.5f, 1f), (-262.5f, 60.5f, 0.6f),
            }) Tooth(x, z, size, false);
            foreach (var (x, z, size) in new[] { (-250f, 97f, 0.8f), (-253f, 100f, 0.55f), (-246f, 95f, 0.6f), (-258f, 58f, 1f), (-254f, 51f, 0.8f), (-263f, 53f, 0.9f), (-259f, 47f, 0.7f), (-251f, 56f, 0.6f), (-238f, 92f, 0.3f) })
                Tooth(x, z, size, true);
            foreach (var (x, z, size) in new[] { (-258f, 44.6f, 2.6f), (-247f, 53f, 1.1f), (-269f, 57.5f, 1.3f), (-256f, 103.5f, 0.9f), (-243f, 94f, 0.7f), (-265.5f, 78f, 0.6f), (-251f, 63.8f, 0.9f) })
            {
                var stone = Put("Kristal", x, z, Between(0, 360), Solid.Mesh, Ground(x, z) - Land.At(x, z) - 0.1f * size, size);
                Lamp(stone.transform.position + Vector3.up * (1 + 0.5f * size), new Color(0.5f, 0.42f, 1), 9 + 5 * size, 26 * size, 0.08f, stone.transform);
            }
            foreach (var (x, z) in new[] { (-218.6f, 77.6f), (-232f, 90.2f), (-244.4f, 100.5f), (-252.4f, 89.4f), (-264.6f, 84.4f), (-252.6f, 65.2f), (-266.5f, 48f), (-249f, 50.5f) })
            {
                var torch = Torch(x, z);
                torch.transform.position += Vector3.up * (Ground(x, z) - Land.At(x, z));
                Lamp(torch.transform.position + Vector3.up * 2, new Color(1, 0.62f, 0.32f), 17, 38, 0.2f, torch.transform);
            }
        }

        static void Tooth(float x, float z, float size, bool hanging)
        {
            float ground = Ground(x, z);
            if (!hanging)
            {
                Put("Stalagmit" + random.Next(1, 3), x, z, Between(0, 360), Solid.Mesh, ground - Land.At(x, z) - 0.2f, size);
                return;
            }
            if (!Physics.Raycast(new Vector3(x, ground + 1, z), Vector3.up, out var roof, 20, Layers.World)) return;
            var tooth = Put("Stalagmit" + random.Next(1, 3), x, z, Between(0, 360), Solid.None, 0, size);
            tooth.transform.position = roof.point + Vector3.up * 0.25f;
            tooth.transform.rotation = Quaternion.Euler(180, 0, 0) * tooth.transform.rotation;
        }

        static void Lamp(Vector3 at, Color colour, float reach, float strength, float restless, Transform parent)
        {
            var lamp = new GameObject("Cahaya").AddComponent<Light>();
            lamp.transform.SetParent(parent, true);
            lamp.transform.position = at;
            lamp.type = LightType.Point;
            lamp.color = colour;
            lamp.range = reach;
            var flame = lamp.gameObject.AddComponent<Flame>();
            flame.strength = strength;
            flame.restless = restless;
        }

        /// <summary>The floor someone stands on, which in the cave lies under the hill.</summary>
        static float Ground(float x, float z) => Den.Contains(new Vector2(x, z)) ? Height(x, z, 2) : Land.At(x, z);

        /// <summary>Candi Cangkuang: 8.5 m tall, on an island in a small lake.</summary>
        static void Lake()
        {
            Put("Candi", 65, 178, 90);
            foreach (int side in new[] { -1, 1 }) Statue(56.5f, 178 + side * 5.5f, 270);
            Scaffold(64, 170.5f, 1);
            Deck(26.6f, 157.6f, 35.4f, 160, 0.12f);
            Moor(33.4f, 163.2f, 95);
            foreach (var (x, z) in new[] { (52f, 188f), (78f, 160f), (79f, 189f) }) Put("Palem2", x, z, Between(0, 360), Solid.Trunk);
            Hide(74, 184, 5, 5);
            Hide(14, 162, 7, 5);
            Hide(18, 184, 6, 6);
        }

        /// <summary>The grove of six inscribed stones at Kawali.</summary>
        static void AstanaGede()
        {
            Put("Prasasti", -38, 193, 180, Solid.Box, 0, 1.35f);
            for (int i = 0; i < 5; i++)
            {
                float a = (150 + i * 60) * Mathf.Deg2Rad;
                Put("Prasasti", -38 + Mathf.Sin(a) * 20, 175 + Mathf.Cos(a) * 19, a * Mathf.Rad2Deg + 180, Solid.Box, 0, 0.75f + i % 3 * 0.1f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = (120 + i * 60) * Mathf.Deg2Rad;
                Statue(-38 + Mathf.Sin(a) * 21, 175 + Mathf.Cos(a) * 20, a * Mathf.Rad2Deg + 180);
            }
            Put("Lawang", -12.5f, 173, 270);
            foreach (int side in new[] { -1, 1 })
            {
                Torch(-17.5f, 173 + side * 4.4f);
                Umbul(-8, 173 + side * 4.6f, "Umbul maroon");
            }
            Put("Beringin", -76, 188, 40, Solid.Trunk);
            Put("Beringin", -74, 152, 190, Solid.Trunk, 0, 0.85f);
            foreach (var (x, z) in new[] { (-10f, 200f), (-9f, 152f), (-62f, 204f) }) Put("Pohon", x, z, Between(0, 360), Solid.Trunk);
        }

        /// <summary>A carved deity on a stone block.</summary>
        static void Statue(float x, float z, float facing)
        {
            float ground = Land.At(x, z);
            Slab("Lapik", x - 0.75f, z - 0.75f, x + 0.75f, z + 0.75f, ground + 0.3f, "Kuta", 2, true, 0.6f);
            Slab("Lapik", x - 0.6f, z - 0.6f, x + 0.6f, z + 0.6f, ground + 0.62f, "Kuta", 2, true, 0.4f);
            Put("Arca", x, z, facing, Solid.Box, 0.6f);
        }

        /// <summary>Woodland on the ground that used to lie bare: both flanks of the swidden, the palace's back and the lake's far shore.</summary>
        static void Groves()
        {
            foreach (var (x, z) in Shardspots) taken.Add(new Vector3(x, 2, z));
            foreach (var (x, z) in new[] { (24f, -93.4f), (24f, -86f), (-26f, -33f), (-19f, -80f), (-20f, -72f), (19f, -80f) }) taken.Add(new Vector3(x, 4, z));
            Wood((_, _) => true,
                (Rect.MinMaxRect(-98, -119, -34, -62), 88), (Rect.MinMaxRect(38, -119, 98, -62), 80),
                (Rect.MinMaxRect(-98, 136, -62, 209), 62), (Rect.MinMaxRect(-58, 197, 26, 210), 26), (Rect.MinMaxRect(-97, 54, -82, 130), 18), (Rect.MinMaxRect(82, 60, 98, 138), 20),
                (Rect.MinMaxRect(-98, -192, -58, -178), 14), (Rect.MinMaxRect(60, -192, 98, -178), 14), (Rect.MinMaxRect(7, 134, 28, 166), 12));
            WetanGroves();
        }

        /// <summary>Trees with ferns at their feet, in rectangles with a number to grow in each.</summary>
        static void Wood(Func<float, float, bool> free, params (Rect area, int count)[] stands)
        {
            string[] woodland = { "Saga", "Pohon", "Gaharu", "Awi", "Saga", "Palem2", "Gaharu", "Pohon", "Pisang" };
            foreach (var (area, count) in stands)
                for (int tries = 0, grown = 0; tries < count * 8 && grown < count; tries++)
                {
                    float x = Between(area.xMin, area.xMax), z = Between(area.yMin, area.yMax);
                    string kind = woodland[random.Next(woodland.Length)];
                    float room = kind == "Saga" ? 3.4f : 1.8f;
                    if (Wet(x, z) || !free(x, z) || taken.Exists(t => Vector2.Distance(new Vector2(t.x, t.z), new Vector2(x, z)) < t.y + room)) continue;
                    grown++;
                    Put(kind, x, z, Between(0, 360), Solid.Trunk, -0.12f, Between(0.75f, 1.25f) * (kind is "Saga" or "Gaharu" ? 0.8f : 1));
                    // Ferns and seedlings gather at the foot of a tree.
                    for (int i = random.Next(1, 4); i > 0; i--)
                        Put(random.Next(3) == 0 ? "Semak" : "Pakis", x + Between(-2.6f, 2.6f), z + Between(-2.6f, 2.6f), Between(0, 360), Solid.None, 0, Between(0.7f, 1.3f));
                }
        }

        /// <summary>Bamboo and trees along the playable edge.</summary>
        static void Outskirts()
        {
            foreach (int side in new[] { -1, 1 })
                for (float z = South; z < North; z += 6)
                {
                    if (side < 0 ? z > ForestSouth - 6 && z < ForestNorth + 6 : z > WetanSouth - 6 && z < WetanNorth + 6) continue;
                    if (random.NextDouble() < 0.7) Grow("Awi", side * Between(102, 113), z + Between(-3, 3), Solid.None, Between(0.7f, 1.5f));
                    if ((int)z % 4 == 0) Grow(z % 8 == 0 ? "Saga" : "Gaharu", side * Between(114, 124), z, Solid.None, 1.2f);
                }
            for (float x = West; x < East; x += 6)
            {
                Put("Awi", x + Between(-3, 3), South - Between(3, 12), Between(0, 360), Solid.None, 0, Between(0.8f, 1.5f));
                Put("Awi", x + Between(-3, 3), North + Between(3, 12), Between(0, 360), Solid.None, 0, Between(0.8f, 1.5f));
            }
            for (int i = 0; i < 14; i++) Grow("Awi", (i % 2 == 0 ? -1 : 1) * Between(84, 97), i < 7 ? Between(-190, -66) : Between(140, 200), Solid.Trunk, 1.1f);
        }

        /// <summary>A thicket the player can crouch in.</summary>
        static void Hide(float x, float z, float width, float depth)
        {
            var spot = new GameObject("Semak").AddComponent<HideSpot>();
            spot.transform.SetParent(world, false);
            spot.transform.position = new Vector3(x, Land.At(x, z), z);
            spot.size = new Vector2(width, depth);
            for (float a = 0.6f; a < width; a += 1.15f)
                for (float b = 0.6f; b < depth; b += 1.15f)
                {
                    bool rim = a < 1 || b < 1 || a > width - 1.2f || b > depth - 1.2f;
                    var plant = Put(rim && random.Next(5) == 0 ? "Pakis" : "Semak", x - width / 2 + a + Between(-0.25f, 0.25f), z - depth / 2 + b + Between(-0.25f, 0.25f),
                        Between(0, 360), Solid.None, 0, Between(0.85f, 1.1f));
                    foreach (var r in plant.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                }
        }

        /// <summary>A hidden box on a model, in the axes of its Blender file, leaning by some degrees towards -X.</summary>
        static void Slab(GameObject go, Vector3 centre, Vector3 size, float lean)
        {
            var box = new GameObject("Inti").AddComponent<BoxCollider>();
            float metre = 1 / go.transform.lossyScale.x;
            box.transform.SetParent(go.transform, false);
            box.transform.localPosition = new Vector3(centre.x, centre.y, -centre.z) * metre;
            box.transform.localRotation = Quaternion.Euler(0, lean, 0);
            box.size = size * metre;
        }

        /// <summary>Stacked bamboo platforms that climb as one smooth wall.</summary>
        static void Scaffold(float x, float z, int storeys)
        {
            const float storey = 7.1f;
            Land.Level(Rect.MinMaxRect(x - 2, z - 1.5f, x + 2, z + 1.5f), Land.At(x, z), 4);
            float ground = Land.At(x, z);
            for (int i = 0; i < storeys; i++) Put("Andang", x, z, 0, Solid.None, i * storey);
            var face = new GameObject("Muka andang").AddComponent<BoxCollider>();
            face.transform.SetParent(world, false);
            face.transform.position = new Vector3(x, ground + storeys * storey / 2, z);
            face.size = new Vector3(3, storeys * storey, 1.2f);
        }

        /// <summary>The southern sea with its cliffs, rocks and stacks. Only the sky mode gets this far.</summary>
        static void Segara()
        {
            var sea = new GameObject("Laut", typeof(MeshFilter), typeof(MeshRenderer), typeof(Laut));
            sea.transform.SetParent(world, false);
            var water = sea.GetComponent<MeshRenderer>();
            water.sharedMaterial = Materials.Get("Laut");
            water.shadowCastingMode = ShadowCastingMode.Off;
            water.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Stacks in the surf.
            foreach (var (x, z, scale) in new[] { (72f, -560f, 1.25f), (-88f, -588f, 1.6f), (128f, -668f, 1.9f), (-150f, -690f, 1.1f), (18f, -716f, 1.35f), (-34f, -520f, 0.7f), (205f, -585f, 1.5f), (-240f, -610f, 2f), (40f, -840f, 2.2f) })
                Crag("Tihang", x, z, Between(0, 360), scale, Siege.Sea - 5 * scale);
            // Scanned cliffs are open at the back, so each leans against the land and looks out to sea.
            for (float x = -330; x < 330; x += Between(34, 52))
            {
                float z = Land.Coast(x), slope = Mathf.Atan2(Land.Coast(x + 12) - Land.Coast(x - 12), 24) * Mathf.Rad2Deg;
                float high = Land.Height(x, z + 14);
                bool broad = random.Next(3) == 0;
                if (high > 9) Crag(broad ? "Tebing1" : "Tebing2", x, z - 3, 180 - slope, broad ? Between(0.7f, 1) : Between(1.3f, 1.8f), Siege.Sea - 3, high - 0.5f);
                for (int i = 0; i < 2; i++)
                {
                    float across = x + Between(-18, 18), off = Between(2, 26);
                    Crag(i == 0 ? "Karangan1" : "Karangan2", across, Land.Coast(across) - off, Between(0, 360), Between(0.8f, 1.5f) * (i == 0 ? 0.5f : 1), Mathf.Max(Land.Height(across, Land.Coast(across) - off), Siege.Sea - 1.5f) - 0.3f);
                }
            }
        }

        /// <summary>A rock with its foot at a height above the sea, solid for those who fly. With a top it is stretched to reach it.</summary>
        static void Crag(string model, float x, float z, float facing, float scale, float foot, float top = 0)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Model(model), world);
            go.transform.localScale *= scale;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, facing + ModelTurn, 0) * go.transform.rotation);
            if (top > 0)
            {
                var stretched = new GameObject(model).transform;
                stretched.SetParent(world, false);
                go.transform.SetParent(stretched, true);
                stretched.localScale = new Vector3(1, (top - foot) / Extent(go).size.y, 1);
                go = stretched.gameObject;
            }
            go.transform.position = new Vector3(x, foot - Extent(go).min.y, z);
        }

        static void Walls()
        {
            void Wall(float x, float z, float width, float depth)
            {
                var w = new GameObject("Batas") { layer = Layers.Boundary }.AddComponent<BoxCollider>();
                w.transform.SetParent(world, false);
                w.transform.position = new Vector3(x, 40, z);
                w.size = new Vector3(width, 120, depth);
            }
            Wall(West - 1, (South + ForestSouth) / 2, 2, ForestSouth - South);
            Wall(West - 1, (ForestNorth + North) / 2, 2, North - ForestNorth);
            Wall((ForestWest + West) / 2, ForestSouth - 1, West - ForestWest, 2);
            Wall((ForestWest + West) / 2, ForestNorth + 1, West - ForestWest, 2);
            Wall(ForestWest - 1, (ForestSouth + ForestNorth) / 2, 2, ForestNorth - ForestSouth);
            Wall(East + 1, (South + WetanSouth) / 2, 2, WetanSouth - South);
            Wall(East + 1, (WetanNorth + North) / 2, 2, North - WetanNorth);
            Wall((East + WetanEast) / 2, WetanSouth - 1, WetanEast - East, 2);
            Wall((East + WetanEast) / 2, WetanNorth + 1, WetanEast - East, 2);
            Wall(WetanEast + 1, (WetanSouth + WetanNorth) / 2, 2, WetanNorth - WetanSouth);
            Wall(0, South - 1, East - West, 2);
            Wall(0, North + 1, East - West, 2);
        }

        // ---- Light and systems ------------------------------------------------------------

        static Light Look(out Volume volume)
        {
            var sky = Materials.Get("Langit");
            sky.SetFloat("_Cover", 0.46f);
            var toSun = SunDirection((Texture2D)sky.GetTexture("_MainTex"), out _);
            // Turn the panorama so its sun stands in the west, and lift the light a little above the painted sun.
            float azimuth = Mathf.Atan2(toSun.x, toSun.z) * Mathf.Rad2Deg;
            const float west = 292;
            sky.SetFloat("_Rotation", Mathf.Repeat(azimuth - west, 360));
            foreach (var water in new[] { "Air", "Air Kawah", "Laut" }) Materials.Get(water).SetFloat("_Rotation", sky.GetFloat("_Rotation"));
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.SkyCool * 1.02f;
            RenderSettings.ambientEquatorColor = Palette.Hex("6F6A70");
            RenderSettings.ambientGroundColor = Palette.GroundWarm;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            var sun = new GameObject("Matahari").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.97f;
            // Clouds drift their shadows over the land.
            sun.cookie = Materials.CloudShadow();
            sun.GetUniversalAdditionalLightData().lightCookieSize = Vector2.one * 520;
            sun.transform.rotation = Quaternion.Euler(31, west + 180, 0);
            RenderSettings.sun = sun;

            volume = new GameObject("Tata warna").AddComponent<Volume>();
            volume.isGlobal = true;
            const string path = "Assets/Game/Prefabs/Look.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Effect<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>();
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            Effect<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom = Effect<Bloom>();
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            Effect<Vignette>().intensity.Override(0.23f);
            var grade = Effect<ColorAdjustments>();
            grade.contrast.Override(24);
            grade.postExposure.Override(0.35f);
            // Shadows lean towards the blue of the sky, light towards the sun.
            var tones = Effect<ShadowsMidtonesHighlights>();
            tones.shadows.Override(new Vector4(0.95f, 0.98f, 1.06f, 0));
            tones.highlights.Override(new Vector4(1.08f, 1.01f, 0.9f, 0));
            volume.sharedProfile = profile;

            Pipelines.Set();
            return sun;
        }

        /// <summary>Direction of the brightest pixel of a latitude-longitude panorama, as Skybox/Panoramic draws it.</summary>
        static Vector3 SunDirection(Texture2D panorama, out float brightest)
        {
            var pixels = panorama.GetPixels();
            brightest = 0;
            int at = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                float v = pixels[i].maxColorComponent;
                if (v <= brightest) continue;
                brightest = v;
                at = i;
            }
            float u = (at % panorama.width + 0.5f) / panorama.width, w = (at / panorama.width + 0.5f) / panorama.height;
            float longitude = (0.5f - u) * 2 * Mathf.PI, latitude = (w - 0.5f) * Mathf.PI;
            return new Vector3(Mathf.Cos(longitude) * Mathf.Cos(latitude), Mathf.Sin(latitude), Mathf.Sin(longitude) * Mathf.Cos(latitude));
        }

        static void Systems(Light sun, Volume volume)
        {
            var game = new GameObject("Game");
            game.AddComponent<GameManager>();
            game.AddComponent<EnemyDirector>();
            game.AddComponent<Audio>();
            game.AddComponent<QuestLine>();
            game.AddComponent<WorldMemory>().Bind(volume, sun);
            game.AddComponent<Cuaca>();
            var ui = new GameObject("UI");
            ui.AddComponent<Hud>();
            ui.AddComponent<Markers>();
            ui.AddComponent<DialogueBox>();
            ui.AddComponent<Menus>();
            ui.AddComponent<Cinema>();
            new GameObject("Suasana").AddComponent<Ambience>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Load("Raka"));
            player.transform.SetPositionAndRotation(new Vector3(-1, 0.1f, -170), Quaternion.identity);

            var rig = new GameObject("Camera rig").AddComponent<CameraRig>();
            var main = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CinemachineBrain)) { tag = "MainCamera" };
            main.GetComponent<Camera>().farClipPlane = 1700;
            main.GetComponent<Camera>().nearClipPlane = 0.12f;
            main.GetComponent<CinemachineBrain>().IgnoreTimeScale = true;
            var data = main.GetComponent<Camera>().GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var cam = new GameObject("Orbit camera").AddComponent<CinemachineCamera>();
            cam.Follow = rig.transform;
            cam.Lens.FarClipPlane = 1700;
            cam.Lens.NearClipPlane = 0.12f;
            var follow = cam.gameObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.Damping = new Vector3(0.05f, 0.1f, 0.12f);
            follow.ShoulderOffset = new Vector3(0.35f, 0.1f, 0);
            follow.VerticalArmLength = 0.15f;
            follow.CameraSide = 1;
            follow.CameraDistance = 4.7f;
            follow.AvoidObstacles = new CinemachineThirdPersonFollow.ObstacleSettings
            {
                Enabled = true, CollisionFilter = Layers.World, CameraRadius = 0.22f, DampingIntoCollision = 0.05f, DampingFromCollision = 0.5f,
            };
            cam.gameObject.AddComponent<CinemachineImpulseListener>().Gain = 0.5f;
            var impulse = rig.gameObject.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration = 0.18f;
            rig.Bind(cam, follow, impulse);
        }

        // ---- Things to do -----------------------------------------------------------------

        static float Height(float x, float z, float from = 80) =>
            Physics.Raycast(new Vector3(x, from, z), Vector3.down, out var hit, from + 5, Layers.World) ? hit.point.y : 0;

        static void Viewpoints()
        {
            Perch("Huma", 24, -93.4f, 0, 7.5f);
            Perch("Parigi", -26, -40.9f, 0, 8);
            Perch("Rimba", -172, 46.6f, 0, 7);
            Perch("Surawisesa", -5, 99.4f, 180, 8);
            Perch("Cangkuang", 64, 169.9f, 180, 7);
            Perch("Curug", 200, 138.4f, 180, 8);
            Perch("Karang", 233, 31.6f, 0, 7);
        }

        /// <summary>A plank over the highest point near a roof edge, with a hay cart below its tip.</summary>
        static void Perch(string id, float x, float z, float facing, float leap)
        {
            var forward = Quaternion.Euler(0, facing, 0) * Vector3.forward;
            float top = 0;
            for (float back = -1.5f; back <= 0.6f; back += 0.3f) top = Mathf.Max(top, Height(x + forward.x * back, z + forward.z * back));
            var tip = new Vector3(x, top + 0.12f, z);
            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "Titik pandang " + id;
            plank.transform.SetParent(world, false);
            plank.transform.SetPositionAndRotation(tip - forward * 0.7f - Vector3.up * 0.08f, Quaternion.Euler(0, facing, 0));
            plank.transform.localScale = new Vector3(0.9f, 0.16f, 2.8f);
            plank.GetComponent<Renderer>().sharedMaterial = Materials.Get("Kayu");

            var land = tip + forward * leap;
            float ground = Height(land.x, land.z, 3);
            Put("Jerami", land.x, land.z, facing + 90, Solid.None);
            var view = new GameObject("Viewpoint " + id).AddComponent<Viewpoint>();
            view.transform.SetParent(world, false);
            view.transform.position = tip;
            view.id = id;
            view.hay = new GameObject("Hay").transform;
            view.hay.SetParent(view.transform, false);
            view.hay.position = new Vector3(land.x, ground + 0.7f, land.z);
        }

        static Npc Stand(string prefab, string id, float x, float z, float facing)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Load(prefab), world);
            go.transform.SetPositionAndRotation(new Vector3(x, Height(x, z, 2.5f), z), Quaternion.Euler(0, facing, 0));
            var npc = go.AddComponent<Npc>();
            npc.id = id;
            return npc;
        }

        static void People()
        {
            Stand("KiWira", "KiWira", 3, -158, 210);
            Stand("WargaB", "Entin", 13, 30, 220);
            Stand("Prabu", "Prabu", 6, 92, 190).appears = QuestLine.PalaceFreed;
            Stand("WargaC", "Darma", -16.6f, -116.4f, 200);
            Stand("WargaA", "Empu", 28.2f, -5.6f, 270);
            const string man = "WargaA", woman = "WargaB", lad = "WargaC";
            // The village on its rounds.
            Resident(man, "Walk", "Idle", -5.5f, -184, -5.5f, -122);
            Resident(woman, "WalkF", "Idle", 5, -118, 5, -168);
            Resident(lad, "Carry", "Idle", -26, -156, -26, -180);
            Resident(woman, "Carry", "Idle", 26, -138, 26, -174);
            Resident(man, "Stroll", "Listen", -44, -132, -22, -132);
            Work(woman, "Talk", 9.6f, -160.6f, 100);
            Work(lad, "Listen", 11, -160.9f, 280);
            Work(man, "Sit", -11.5f, -157.2f, 120);
            Work(lad, "Sit", -10, -158.4f, 330);
            Work(man, "Hammer", 9, -135.4f, 330);
            Work(lad, "Harvest", -80, -160.6f, 180);
            Work(woman, "Harvest", -76.6f, -161.4f, 200);
            Work(man, "Plant", -84, -159, 90);
            Work(woman, "Harvest", 79, -159, 160);
            Work(lad, "Plant", 83, -157.6f, 270);
            // The capital.
            Resident(man, "Walk", "Listen", -30, -4, -30, 28);
            Resident(woman, "WalkF", "Idle", 10, 0, 30, 0);
            Resident(lad, "Carry", "Idle", 8, 41, -12, 43);
            Resident(man, "Stroll", "Talk", 34.8f, -10, 34.8f, 40);
            Resident(woman, "WalkF", "Listen", 25.2f, 13, 25.2f, 40);
            Resident(lad, "Carry", "Idle", 53.5f, -30, 53.5f, 46);
            Resident(woman, "Carry", "Idle", -53.5f, 44, -53.5f, -28);
            Resident(man, "Walk", "Idle", 38, 7, 84, 7);
            Resident(man, "Stroll", "Listen", -42, 7.6f, -92, 7.6f);
            Work(woman, "Talk", 22.8f, 15.4f, 80);
            Work(man, "Listen", 24, 15.8f, 260);
            Work(woman, "Listen", 27.6f, 25.6f, 90);
            Work(lad, "Talk", 27.4f, 18, 80);
            Work(man, "Talk", 20, 27.4f, 140);
            Work(woman, "Listen", 21, 26, 320);
            Work(lad, "Hammer", 25.2f, 7.4f, 100);
            Work(man, "Sit", -13, 17, 60);
            Work(woman, "Sit", -11.8f, 18.4f, 220);
            WetanPeople();
        }

        static Townsfolk Resident(string prefab, string gait, string rest, float x0, float z0, float x1, float z1)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Load(prefab), world);
            var who = go.AddComponent<Townsfolk>();
            who.gait = gait;
            who.rest = rest;
            who.from = new Vector3(x0, Land.At(x0, z0), z0);
            who.to = new Vector3(x1, Land.At(x1, z1), z1);
            go.transform.position = who.from;
            return who;
        }

        /// <summary>Someone busy in one place.</summary>
        static void Work(string prefab, string job, float x, float z, float facing) =>
            Resident(prefab, "Walk", job, x, z, x, z).transform.rotation = Quaternion.Euler(0, facing, 0);

        static void Shards()
        {
            for (int i = 0; i < Shardspots.Length; i++)
            {
                var (x, z) = Shardspots[i];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Model("Serpihan"), world);
                go.transform.position = new Vector3(x, (Den.Contains(new Vector2(x, z)) ? Ground(x, z) : Height(x, z, 60)) + 0.9f, z);
                go.AddComponent<ShardPickup>().id = "shard" + i;
            }
        }

        static readonly (float, float)[] Shardspots =
        {
            (-14f, -178f), (15f, -142f), (-34f, -170f), (56f, -176f), (-46f, -122f), (40f, -130f), (24f, -94f), (-26f, -78f), (60f, -90f), (-64f, -84f),
            (0f, -45f), (60f, -45f), (-70f, -45f), (-44f, -15f), (44f, 34f), (-63f, 20f), (63f, -15f), (-19f, 26f),
            (0f, 114f), (34f, 98f), (-40f, 126f), (76f, 178f), (-38f, 198f), (20f, 200f),
            (-59f, 106.4f), (68f, 119f), (-75f, 34f), (-130f, 44f), (-172f, 46f), (-150f, 110f), (-199f, 90f), (-248f, 101f), (-262f, 48f),
            (128f, 20f), (143f, 73f), (140f, 94f), (214f, 135f), (222f, 150f), (250f, 21f), (240f, -14f), (268f, -10f), (312f, 20f), (290f, 141f), (206f, 7f),
        };

        static EncounterZone Zone(string id, float x, float z, bool ambient = false)
        {
            var zone = new GameObject("Fight " + id).AddComponent<EncounterZone>();
            zone.transform.SetParent(world, false);
            zone.transform.position = new Vector3(x, Ground(x, z) + 0.2f, z);
            zone.id = id;
            zone.ambient = ambient;
            return zone;
        }

        static EncounterZone Add(this EncounterZone zone, string prefab, int wave, params float[] path)
        {
            var points = Enumerable.Range(0, path.Length / 2).Select(i => new Vector3(path[i * 2], Ground(path[i * 2], path[i * 2 + 1]) + 0.1f, path[i * 2 + 1])).ToArray();
            zone.spawns.Add(new EncounterZone.Spawn { prefab = prefab, wave = wave, at = points[0], patrol = points.Length > 1 ? points : Array.Empty<Vector3>() });
            return zone;
        }

        static void Fights()
        {
            const string grunt = "JurigKabut", brute = "JurigButa", caster = "JurigDukun", soldier = "Wadya";
            Zone("Huma", 0, -88).Add(grunt, 0, -8, -98, 6, -98).Add(grunt, 0, -20, -86, -20, -72).Add(grunt, 0, 19, -80, 6, -80).Add(grunt, 0, 1, -70);
            Zone("Parigi", 0, -42).Add(soldier, 0, -7, -60, 7, -60).Add(soldier, 0, 0, -51).Add(soldier, 0, -10, -34, 8, -34).Add(soldier, 0, 22, -32, 22, -20)
                .Add(soldier, 0, -22, -30, -8, -24).Add(brute, 0, 0, -26, 0, -36);
            Zone("Buruan", 0, 18).Add(grunt, 0, -8, 8, 8, 8).Add(grunt, 0, -10, 28, -24, 36).Add(caster, 0, 4, 38).Add(brute, 0, 0, 22, 14, 22)
                .Add(grunt, 1, -14, 0).Add(grunt, 1, 16, 14).Add(caster, 1, 24, 42).Add(caster, 1, -26, 14);
            Zone("Surawisesa", 0, 92).Add(soldier, 0, -13, 79, 13, 79).Add(soldier, 0, -15, 90, -15, 118).Add(soldier, 0, 15, 118, 15, 92)
                .Add(soldier, 0, -3, 93, 4, 88).Add(soldier, 0, -10, 125, 10, 125).Add(soldier, 0, 32, 110, 28, 90).Add(brute, 0, -29, 90, -29, 106);
            Zone("Rimba", -140, 34).Add(grunt, 0, -122, 10, -130, 24).Add(caster, 0, -146, 40).Add(grunt, 0, -136, 34, -150, 44).Add(brute, 0, -152, 47, -140, 36)
                .Add(grunt, 1, -160, 56).Add(grunt, 1, -130, 40).Add(caster, 1, -148, 28);
            Zone("Gua", -258, 56).Add(soldier, 0, -226, 83, -238, 92).Add(grunt, 0, -246, 98, -253, 94).Add(caster, 0, -252, 101).Add(grunt, 0, -265, 78)
                .Add(brute, 0, -258, 52, -254, 60).Add(soldier, 0, -262, 58, -252, 48).Add(caster, 0, -250, 47)
                .Add(brute, 1, -262, 50).Add(soldier, 1, -252, 54).Add(caster, 1, -256, 62);
            Zone("Kasatrian", 62, 97, true).Add(soldier, 0, 56, 90, 70, 90, 70, 104).Add(soldier, 0, 62, 100);
            Zone("Astana", -38, 174).Add("DalemKabut", 0, -38, 178);
            Zone("Situ", 26, 173, true).Add(grunt, 0, 22, 166, 22, 180).Add(soldier, 0, 10, 173, 26, 173).Add(caster, 0, 54, 184);
            WetanFights();
            Zone("Leuit", -30, 60, true).Add(soldier, 0, -36, 64, -14, 64).Add(grunt, 0, 30, 64, 14, 64);
        }

        /// <summary>Where a line can be cast: the place to stand, the way to face, and what swims there.</summary>
        static void Fishing()
        {
            void Spot(string id, float x, float z, float facing, float reach, params string[] fish)
            {
                var spot = new GameObject("Pancing " + id).AddComponent<FishingSpot>();
                spot.transform.SetParent(world, false);
                spot.transform.SetPositionAndRotation(new Vector3(x, Height(x, z, 3), z), Quaternion.Euler(0, facing, 0));
                spot.cast = spot.transform.position + spot.transform.forward * reach;
                spot.cast.y = Land.Water;
                spot.fish = fish;
            }
            Spot("Ci Muntur", -18.8f, -108.4f, 0, 4.6f, "Tawes", "Tawes", "Kancra");
            Spot("Leuwi", 37, -111.6f, 0, 6, "Kancra", "Kancra", "Tawes");
            Spot("Talaga", -127, 92.7f, 0, 9, "Gabus", "Gabus", "Tawes");
            Spot("Situ", 34.6f, 158.8f, 90, 7.5f, "Tawes", "Gabus", "Kancra");
            Spot("Ci Tanduy", 199.4f, 17, 90, 6.5f, "Kancra", "Tawes", "Kancra");
        }

        static void Wildlife()
        {
            void Herd(string prefab, params float[] places)
            {
                for (int i = 0; i < places.Length; i += 2)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs.Load(prefab), world);
                    go.transform.SetPositionAndRotation(new Vector3(places[i], Land.At(places[i], places[i + 1]), places[i + 1]), Quaternion.Euler(0, Between(0, 360), 0));
                }
            }
            Herd("Rusa", -112, 70, 66, -93, -190, 25, 126, -20);
            Herd("RusaBikang", -109, 75, -114, 66, 70, -90, 62, -97, -186, 21, -194, 20, 130, -24, 133, -18);
            Herd("Mencek", -66, -92, -74, -76, -146, 70, -178, 100, -80, 150, 240, 74, 310, 40);
            Herd("Bagong", 72, -74, -118, 34, -148, 128, -176, 12, -84, 190, 118, 120);
            Herd("Meri", -122, 112, -119, 114, -124, 116, -131, 121, 40, 150, 43, 152, 41, 154, 76, 150, 40, -107, 43, -108, -44, -103, -41, -104, 205, 44, 206, 47);
        }

        static void BakeNavigation()
        {
            var area = new Bounds(new Vector3((ForestWest + WetanEast) / 2, 15, (South + North) / 2), new Vector3(WetanEast - ForestWest, 60, North - South));
            var sources = new List<NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(area, Layers.World, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup> { new() { root = world.Find("Pagunungan"), ignoreFromBuild = true } }, sources);
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.5f;
            settings.agentHeight = 2;
            settings.agentSlope = 40;
            settings.agentClimb = 0.35f;
            settings.minRegionArea = 12;
            var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            const string path = "Assets/Game/Prefabs/Nav.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);
            GameObject.Find("Game").AddComponent<WorldNav>().data = data;
        }
    }
}
