using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Akik.EditorTools
{
    /// <summary>
    /// The shape and cover of the ground: gentle swells, level pads under buildings, a dug moat and lake, forested hills around the
    /// playable country and Gunung Sawal to the north. Heights live in an array until Finish writes two terrains.
    /// </summary>
    public static class Land
    {
        const int Cells = 1024, Cover = 1024, Columns = Cells * 3 / 2;
        const float Floor = -4, Tall = 60;
        /// <summary>The detailed terrain, which reaches past the playable edge.</summary>
        static readonly Rect Near = new(-336, -262, 504, 540);
        /// <summary>A second tile east of it, half as wide and with the same spacing. It starts at this row of the shared grid.</summary>
        const int EastCells = 512, EastRow = 384;
        static readonly Rect Grid = new(Near.x, Near.y, Near.width * 1.5f, Near.height);
        static readonly Rect East = new(Near.xMax, Near.y + Near.height * EastRow / Cells, Near.width / 2, Near.height / 2);
        /// <summary>Where the player can go: the valley with the capital, the forbidden forest west of it, and the country along Ci Tanduy to the east.</summary>
        static readonly Rect Valley = new(-103, -199, 206, 414), Rimba = new(-300, -10, 200, 160), Wetan = new(97, -36, 238, 202);
        public const float Water = -0.6f, Bed = -1.5f;
        /// <summary>The forest of Gunung Sawal, where the second act of the sky mode is fought.</summary>
        static readonly Rect Slope = Rect.MinMaxRect(-190, 260, 380, 700);

        static float[,] heights;
        static readonly List<(Rect area, float ragged)> trodden = new();
        static readonly List<(Vector2[] points, float half)> trails = new();
        static readonly List<Vector3> shaded = new();
        static readonly List<(Vector2 centre, float radius)> ashen = new();

        static float Noise(float x, float z, float metres) =>
            Mathf.PerlinNoise(x / metres + 311.7f, z / metres + 173.3f) * 0.65f + Mathf.PerlinNoise(x / metres * 2.7f + 71.1f, z / metres * 2.7f + 19.9f) * 0.35f;

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));

        /// <summary>Metres inside a rectangle, negative outside.</summary>
        static float Inside(Rect r, float x, float z)
        {
            float dx = Mathf.Min(x - r.xMin, r.xMax - x), dz = Mathf.Min(z - r.yMin, r.yMax - z);
            return dx < 0 && dz < 0 ? -Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Min(dx, dz);
        }

        static float Outside(float x, float z) => -Mathf.Max(Inside(Valley, x, z), Inside(Rimba, x, z), Inside(Wetan, x, z));

        /// <summary>Metres inside the detailed ground, seam included.</summary>
        static float Detailed(float x, float z) =>
            Mathf.Max(Inside(Near, x, z), Inside(East, x, z), Inside(Rect.MinMaxRect(East.x - 40, East.y, East.x + 40, East.yMax), x, z));

        /// <summary>Metres to the nearest point of a line through the given points.</summary>
        public static float Away(Vector2[] points, float x, float z)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int i = 1; i < points.Length; i++)
            {
                var way = points[i] - points[i - 1];
                float t = Mathf.Clamp01(Vector2.Dot(p - points[i - 1], way) / way.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, points[i - 1] + way * t));
            }
            return best;
        }

        static Rect Around(Vector2[] points)
        {
            Vector2 low = points[0], high = points[0];
            foreach (var p in points)
            {
                low = Vector2.Min(low, p);
                high = Vector2.Max(high, p);
            }
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        /// <summary>The country before anyone built on it.</summary>
        static float Wild(float x, float z)
        {
            float outside = Outside(x, z);
            float h = (Noise(x, z, 34) - 0.5f) * 1.9f;
            if (outside <= 0) return h;
            h += Smooth(0, 62, outside) * (5 + 17 * Noise(x, z, 75));
            float ridge = 1 - Mathf.Abs(Noise(x, z, 260) * 2 - 1);
            h += Smooth(50, 620, outside) * (30 + 95 * ridge * ridge);
            // Gunung Sawal: a broad old volcano with deep gullies.
            var spoke = new Vector2(x - 110, z - 900);
            float away = spoke.magnitude;
            // The crater cuts off the tip.
            float cone = Mathf.Clamp(1 - away / 640, 0, 0.93f);
            spoke = spoke.normalized * (2.6f * Mathf.Min(1, away / 90));
            float gullies = Mathf.PerlinNoise(spoke.x + 20 + away / 420, spoke.y + 20) * 0.34f;
            h += 330 * Mathf.Pow(cone, 1.55f) * (0.84f + gullies);
            // South of the hills the land breaks off into the sea, here in a cliff and there in a beach.
            float seaward = Coast(x) - z, steep = Steepness(x);
            h = Mathf.Lerp(h, Mathf.Lerp(-1.6f, 24 + 10 * Noise(x, z, 60), steep), Smooth(Mathf.Lerp(-120, -60, steep), -4, seaward));
            return h - Mathf.Lerp(18, 44, steep) * Smooth(0, Mathf.Lerp(110, 26, steep), seaward);
        }

        /// <summary>Where the land ends in the south, and how steeply: 0 a beach, 1 a cliff.</summary>
        public static float Coast(float x) => -445 + (Noise(x, 500, 170) - 0.5f) * 110;
        static float Steepness(float x) => Smooth(0.42f, 0.6f, Noise(x, 900, 150));

        /// <summary>Height anywhere in the country, near or far.</summary>
        public static float Height(float x, float z) => Detailed(x, z) > 0 ? At(x, z) : Wild(x, z);

        public static void Begin()
        {
            trodden.Clear();
            trails.Clear();
            shaded.Clear();
            ashen.Clear();
            heights = new float[Cells + 1, Columns + 1];
            for (int j = 0; j <= Cells; j++)
                for (int i = 0; i <= Columns; i++)
                    heights[j, i] = Wild(X(i), Z(j));
        }

        static float X(int i) => Grid.x + Grid.width * i / Columns;
        static float Z(int j) => Grid.y + Grid.height * j / Cells;

        /// <summary>Ground height, following the shape so far.</summary>
        public static float At(float x, float z)
        {
            float u = Mathf.Clamp((x - Grid.x) / Grid.width * Columns, 0, Columns - 0.001f), v = Mathf.Clamp((z - Grid.y) / Grid.height * Cells, 0, Cells - 0.001f);
            int i = (int)u, j = (int)v;
            return Mathf.Lerp(Mathf.Lerp(heights[j, i], heights[j, i + 1], u - i), Mathf.Lerp(heights[j + 1, i], heights[j + 1, i + 1], u - i), v - j);
        }

        static void Shape(Rect around, System.Func<float, float, float, float> change)
        {
            int Column(float x) => Mathf.Clamp(Mathf.CeilToInt((x - Grid.x) / Grid.width * Columns), 0, Columns);
            int Row(float z) => Mathf.Clamp(Mathf.CeilToInt((z - Grid.y) / Grid.height * Cells), 0, Cells);
            int right = Column(around.xMax), top = Row(around.yMax);
            for (int j = Row(around.yMin); j <= top; j++)
                for (int i = Column(around.xMin); i <= right; i++)
                    heights[j, i] = change(X(i), Z(j), heights[j, i]);
        }

        static Rect Grown(Rect r, float by) => new(r.x - by, r.y - by, r.width + 2 * by, r.height + 2 * by);

        /// <summary>Levels a rectangle to a height and eases back into the land around it.</summary>
        public static void Level(Rect area, float height, float ease = 9) =>
            Shape(Grown(area, ease), (x, z, h) => Mathf.Lerp(height, h, Smooth(0, ease, -Inside(area, x, z))));

        /// <summary>Lowers the ground to the bed inside a rectangle. A ragged shore wanders by that many metres.</summary>
        public static void Dig(Rect area, float bank, float ragged) =>
            Shape(Grown(area, 6), (x, z, h) => Mathf.Lerp(h, Bed, Mathf.Clamp01((Inside(area, x, z) + (Noise(x, z, 11) - 0.5f) * 2 * ragged) / bank)));

        /// <summary>Raises an island or a causeway out of the water.</summary>
        public static void Raise(Rect area, float height, float bank, float ragged) =>
            Shape(Grown(area, 8), (x, z, h) => Mathf.Max(h, Mathf.Lerp(Bed, height, Mathf.Clamp01((Inside(area, x, z) + (Noise(x, z, 9) - 0.5f) * 2 * ragged) / bank + 1))));

        /// <summary>A stream along a line, with firm banks on both sides.</summary>
        public static void Stream(Vector2[] line, float half, float bank) =>
            Shape(Grown(Around(line), half + 9), (x, z, h) =>
            {
                float d = Away(line, x, z) + (Noise(x, z, 9) - 0.5f) * 1.6f;
                h = Mathf.Lerp(Mathf.Max(h, 0), h, Smooth(half + 2, half + 9, d));
                return Mathf.Lerp(h, Bed, Mathf.Clamp01((half - d) / bank));
            });

        /// <summary>A round lake with firm banks and a shore that wanders.</summary>
        public static void Pool(Vector2 centre, Vector2 radii, float bank) =>
            Shape(Rect.MinMaxRect(centre.x - radii.x - 13, centre.y - radii.y - 13, centre.x + radii.x + 13, centre.y + radii.y + 13), (x, z, h) =>
            {
                var from = new Vector2(x - centre.x, z - centre.y);
                float inside = (1 - (from / radii).magnitude) * Mathf.Min(radii.x, radii.y) + (Noise(x, z, 13) - 0.5f) * 7;
                h = Mathf.Lerp(Mathf.Max(h, 0), h, Smooth(2, 9, -inside));
                return Mathf.Lerp(h, Bed, Mathf.Clamp01(inside / bank));
            });

        /// <summary>A steep hill over a rectangle.</summary>
        public static void Hill(Rect area, float height, float ease) =>
            Shape(area, (x, z, h) => h + Smooth(0, ease, Inside(area, x, z)) * (height + (Noise(x, z, 21) - 0.5f) * 9));

        /// <summary>A sloping path along a line, from one height to another.</summary>
        public static void Ramp(Vector2[] line, float from, float to, float half, float ease)
        {
            float length = 0;
            for (int i = 1; i < line.Length; i++) length += Vector2.Distance(line[i - 1], line[i]);
            Shape(Grown(Around(line), half + ease), (x, z, h) =>
            {
                float best = float.MaxValue, at = 0, walked = 0;
                for (int i = 1; i < line.Length; i++)
                {
                    var way = line[i] - line[i - 1];
                    float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, z) - line[i - 1], way) / way.sqrMagnitude), d = Vector2.Distance(new Vector2(x, z), line[i - 1] + way * t);
                    if (d < best) (best, at) = (d, walked + way.magnitude * t);
                    walked += way.magnitude;
                }
                return Mathf.Lerp(Mathf.Lerp(from, to, at / length), h, Smooth(half, half + ease, best));
            });
        }

        /// <summary>A crater: level ash inside a steep ring, open where a trail comes in.</summary>
        public static void Crater(Vector2 centre, float radius, float height, Vector2[] trail)
        {
            ashen.Add((centre, radius));
            float outer = radius * 1.75f;
            Shape(new Rect(centre.x - outer, centre.y - outer, outer * 2, outer * 2), (x, z, h) =>
            {
                float d = Vector2.Distance(centre, new Vector2(x, z)) + (Noise(x, z, 17) - 0.5f) * 5, open = Smooth(12, 4, Away(trail, x, z));
                float ring = Smooth(radius * 0.92f, radius * 1.22f, d) * Smooth(outer, radius * 1.22f, d) * (height + (Noise(x, z, 12) - 0.5f) * 4);
                h = Mathf.Lerp(h, 0.2f, Smooth(radius * 1.1f, radius * 0.9f, d));
                return Mathf.Lerp(h + ring, 0.2f, open * Smooth(outer, radius * 1.3f, d));
            });
        }

        /// <summary>A trodden trail.</summary>
        public static void Trail(Vector2[] points, float half) => trails.Add((points, half));

        /// <summary>Marks bare earth: paths and yards, with an edge that grass eats into.</summary>
        public static void Tread(float x0, float z0, float x1, float z1, float ragged = 1.3f) => trodden.Add((Rect.MinMaxRect(x0, z0, x1, z1), ragged));

        /// <summary>Leaf litter around a trunk.</summary>
        public static void Shade(float x, float z, float radius) => shaded.Add(new Vector3(x, radius, z));

        static float[] CoverAt(float x, float z)
        {
            float bare = 0;
            foreach (var (area, ragged) in trodden)
            {
                float d = Inside(area, x, z);
                if (d < -4) continue;
                bare = Mathf.Max(bare, Smooth(-0.7f, 0.7f, d + (Noise(x, z, 3.2f) - 0.5f) * 2 * ragged));
            }
            foreach (var (points, half) in trails)
                if (Grown(Around(points), half + 3).Contains(new Vector2(x, z)))
                    bare = Mathf.Max(bare, Smooth(-0.8f, 0.8f, half - Away(points, x, z) + (Noise(x, z, 3.2f) - 0.5f) * 2.6f));
            float litter = Smooth(0.56f, 0.72f, Noise(x, z, 19)) * 0.75f;
            // Under the forest most of the ground is leaves, with grass where light comes through.
            if (x < Valley.xMin) litter = Mathf.Max(litter, Smooth(0.36f, 0.56f, Noise(x, z, 14)) * 0.95f);
            foreach (var s in shaded)
            {
                float d = new Vector2(x - s.x, z - s.z).magnitude;
                if (d < s.y + 2) litter = Mathf.Max(litter, Smooth(s.y + 1.5f, s.y * 0.35f, d + (Noise(x, z, 2.5f) - 0.5f) * 3));
            }
            litter = Mathf.Max(litter, Smooth(6, 34, Outside(x, z)) * 0.85f);
            float mud = Smooth(-0.05f, -0.5f, At(x, z) + (Noise(x, z, 4) - 0.5f) * 0.3f);
            if (x > Valley.xMax)
            {
                // The eastern tile has bare rock in place of mud: river beds, steep faces and the ash of the crater.
                mud = Mathf.Max(mud, Smooth(0.75f, 1.2f, new Vector2(At(x + 0.6f, z) - At(x - 0.6f, z), At(x, z + 0.6f) - At(x, z - 0.6f)).magnitude / 1.2f));
                foreach (var (centre, radius) in ashen)
                    mud = Mathf.Max(mud, Smooth(radius * 1.35f, radius * 1.05f, Vector2.Distance(centre, new Vector2(x, z)) + (Noise(x, z, 5) - 0.5f) * 16));
            }
            // Wear within a path, so it is not one flat colour.
            bare *= 0.82f + 0.18f * Noise(x, z, 6);
            float grass = (1 - mud) * (1 - bare), earth = (1 - mud) * bare;
            return new[] { grass * (1 - litter), earth, grass * litter, mud };
        }

        /// <summary>Takes the ground away in a rectangle, for the mouth of a cave.</summary>
        public static void Open(Terrain land, Rect area)
        {
            int x0 = Mathf.RoundToInt((area.xMin - Near.x) / Near.width * Cells), x1 = Mathf.RoundToInt((area.xMax - Near.x) / Near.width * Cells);
            int z0 = Mathf.RoundToInt((area.yMin - Near.y) / Near.height * Cells), z1 = Mathf.RoundToInt((area.yMax - Near.y) / Near.height * Cells);
            land.terrainData.SetHoles(x0, z0, new bool[z1 - z0, x1 - x0]);
        }

        /// <summary>Writes the terrains. The first one returned is the valley, the second the eastern country.</summary>
        public static Terrain[] Finish(Transform world)
        {
            TerrainLayer[] Layers(string suffix, Rect area, TerrainLayer fourth) => new[]
            {
                Layer("Rumput" + suffix, "forrest_ground_01", 3.2f, new Color(0.92f, 1, 0.72f), area),
                Layer("Tanah" + suffix, "dirt_floor", 3.4f, new Color(0.74f, 0.74f, 0.70f), area),
                Layer("Serasah" + suffix, "brown_mud_leaves_01", 3.6f, new Color(1.05f, 1.05f, 0.9f), area),
                fourth,
            };
            float[,,] Paint(Rect area, int cells)
            {
                var cover = new float[cells, cells, 4];
                for (int j = 0; j < cells; j++)
                    for (int i = 0; i < cells; i++)
                    {
                        var c = CoverAt(area.x + area.width * (i + 0.5f) / cells, area.y + area.height * (j + 0.5f) / cells);
                        for (int k = 0; k < c.Length; k++) cover[j, i, k] = c[k];
                    }
                return cover;
            }
            var near = Make("Tanah", Near, Cells + 1, Floor, Tall, Layers("", Near, Layer("Lumpur", "stony_dirt_path", 3, new Color(1.25f, 1.2f, 1.05f), Near)),
                (i, j) => heights[j, i], Paint(Near, Cover), world);
            var east = Make("Tanah Wetan", East, EastCells + 1, Floor, Tall, Layers(" Wetan", East, Layer("Abu", "rock_face_03", 6.5f, new Color(1.5f, 1.55f, 1.6f), East)),
                (i, j) => heights[EastRow + j, Cells + i], Paint(East, Cover / 2), world);
            foreach (var land in new[] { near, east })
            {
                land.heightmapPixelError = 6;
                land.basemapDistance = 160;
            }

            var wide = new Rect(-1300, -1000, 2600, 2600);
            const int steps = 512;
            var forest = new[] { Layer("Rimba", "brown_mud_leaves_01", 23, new Color(0.62f, 0.86f, 0.5f), wide), Layer("Cadas", "aerial_rocks_02", 60, new Color(0.8f, 0.85f, 0.7f), wide), Layer("Keusik", "coast_sand_01", 14, new Color(1.15f, 1.08f, 0.95f), wide) };
            var slopes = new float[steps, steps, 3];
            for (int j = 0; j < steps; j++)
                for (int i = 0; i < steps; i++)
                {
                    float x = wide.x + wide.width * i / steps, z = wide.y + wide.height * j / steps;
                    slopes[j, i, 1] = Smooth(0.45f, 0.8f, Mathf.Abs(Wild(x + 6, z) - Wild(x - 6, z)) / 12 + Mathf.Abs(Wild(x, z + 6) - Wild(x, z - 6)) / 12) * 0.8f;
                    slopes[j, i, 2] = (1 - slopes[j, i, 1]) * Smooth(5, 1.5f, Wild(x, z) + (Noise(x, z, 30) - 0.5f) * 4) * Smooth(-90, -50, Coast(x) - z);
                    slopes[j, i, 0] = 1 - slopes[j, i, 1] - slopes[j, i, 2];
                }
            // Under the detailed terrain the far one drops out of sight.
            var far = Make("Pagunungan", wide, steps + 1, -30, 520, forest, (i, j) =>
            {
                float x = wide.x + wide.width * i / steps, z = wide.y + wide.height * j / steps;
                return Wild(x, z) - 14 * Smooth(-2, 12, Detailed(x, z));
            }, slopes, world);
            far.heightmapPixelError = 10;
            far.basemapDistance = 500;
            return new[] { near, east };
        }

        /// <summary>The pattern is counted from the corner of the near tile, so it runs on across the seam.</summary>
        static TerrainLayer Layer(string name, string set, float metres, Color tint, Rect area)
        {
            string path = $"Assets/Game/Materials/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (!layer) AssetDatabase.CreateAsset(layer = new TerrainLayer(), path);
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Textures/PolyHaven/{set}_diff.jpg");
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Textures/PolyHaven/{set}_nor.jpg");
            layer.tileSize = Vector2.one * metres;
            layer.tileOffset = new Vector2(Mathf.Repeat(area.x - Near.x, metres), Mathf.Repeat(area.y - Near.y, metres));
            layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1);
            // The photograph carries it in its alpha.
            layer.smoothness = 1;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static Terrain Make(string name, Rect area, int resolution, float floor, float tall, TerrainLayer[] layers, System.Func<int, int, float> height, float[,,] cover, Transform world)
        {
            var data = new TerrainData { heightmapResolution = resolution, alphamapResolution = cover.GetLength(0), baseMapResolution = 512 };
            data.size = new Vector3(area.width, tall, area.height);
            var h = new float[resolution, resolution];
            for (int j = 0; j < resolution; j++)
                for (int i = 0; i < resolution; i++)
                    h[j, i] = Mathf.Clamp01((height(i, j) - floor) / tall);
            data.SetHeights(0, 0, h);
            string path = $"Assets/Game/Prefabs/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);
            data.terrainLayers = layers;
            data.SetAlphamaps(0, 0, cover);
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = name;
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(area.x, floor, area.y);
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = Materials.Get("Medan");
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            terrain.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return terrain;
        }

        /// <summary>Forest on the hills: tree cards merged into a few large meshes. Returns nothing the player can touch.</summary>
        public static void Forest(Transform world, System.Random random)
        {
            float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
            foreach (var (card, count, low, high) in new[] { ("KartuPohon", 4300, 0.8f, 1.5f), ("KartuBeringin", 1350, 0.7f, 1.15f), ("KartuSaga", 3300, 0.8f, 1.5f), ("KartuGaharu", 3000, 0.8f, 1.35f), ("KartuAwi", 1500, 0.9f, 1.6f), ("KartuPalem", 700, 0.9f, 1.4f), ("KartuPisang", 600, 0.9f, 1.4f) })
            {
                var source = Prefabs.Model(card).GetComponentInChildren<MeshFilter>();
                var bins = new Dictionary<Vector2Int, List<CombineInstance>>();
                for (int i = 0; i < count; i++)
                {
                    // Dense near the valley rim, thinner with distance.
                    float outside = 7 + 330 * Mathf.Pow((float)random.NextDouble(), 1.9f);
                    var ring = Grown((i % 7) switch { < 3 => Valley, < 5 => Rimba, _ => Wetan }, outside);
                    float along = Between(0, 2 * (ring.width + ring.height));
                    var at = along < ring.width ? new Vector2(ring.xMin + along, ring.yMin)
                        : (along -= ring.width) < ring.height ? new Vector2(ring.xMax, ring.yMin + along)
                        : (along -= ring.height) < ring.width ? new Vector2(ring.xMin + along, ring.yMax)
                        : new Vector2(ring.xMin, ring.yMin + along - ring.width);
                    bool mountain = i % 10 < 3;
                    if (mountain) at = new Vector2(Between(Slope.xMin, Slope.xMax), Between(Slope.yMin, Slope.yMax));
                    if (Outside(at.x, at.y) < 6) continue;
                    float y = Height(at.x, at.y) - 0.4f;
                    // Nor in the river where it comes out of the hills.
                    if (y > (mountain ? 210 : 75) || y < Water) continue;
                    var place = Matrix4x4.TRS(new Vector3(at.x, y, at.y), Quaternion.Euler(0, Between(0, 360), 0), Vector3.one * Between(low, high));
                    var bin = new Vector2Int(Mathf.FloorToInt(at.x / 260), Mathf.FloorToInt(at.y / 260));
                    if (!bins.TryGetValue(bin, out var list)) bins[bin] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = source.sharedMesh, transform = place * source.transform.localToWorldMatrix });
                }
                foreach (var (bin, list) in bins)
                {
                    var mesh = new Mesh { name = $"{card} {bin.x} {bin.y}" };
                    mesh.CombineMeshes(list.ToArray(), true, true);
                    var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(world, false);
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = Materials.Get("Rimba " + card);
                }
            }
        }
    }
}
