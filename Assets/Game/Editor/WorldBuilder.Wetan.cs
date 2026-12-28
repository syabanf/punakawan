using System.Collections.Generic;
using UnityEngine;

namespace Akik.EditorTools
{
    /// <summary>
    /// The country east of the capital. From west to east: the terraces of Lembur Pasir, the river Ci Tanduy with its bamboo bridge and waterfall,
    /// the stones of Karang Kamulyan, and the crater where the last fight takes place.
    /// </summary>
    public static partial class WorldBuilder
    {
        static readonly Vector2[] Tanduy = { new(214, 129), new(211, 118), new(208, 90), new(204, 60), new(207, 30), new(206, 7), new(206, -10), new(210, -40), new(216, -62) };
        static readonly Vector2[] EastRoad = { new(116, 7), new(136, 9), new(160, 6), new(182, 8), new(196, 7) };
        static readonly Vector2[] Terraced = { new(143.5f, 8), new(143.5f, 76) };
        static readonly Vector2[] Upstream = { new(186, 8), new(184, 40), new(181, 66), new(182, 92) };
        static readonly Vector2[] Climb = { new(182, 92), new(176, 108), new(180, 126), new(192, 144) };
        static readonly Vector2[] ToPool = { new(182, 80), new(194, 104), new(200, 126) };
        static readonly Vector2[] Pilgrims = { new(214, 7), new(228, 7), new(250, 5), new(272, 10), new(284, 32), new(288, 58), new(290, 80), new(290, 100) };
        static readonly Vector2 Kawah = new(290, 118);
        const float KawahRadius = 30;

        /// <summary>South edge, north edge and height of the terraces the village stands on.</summary>
        static readonly (float south, float north, float height)[] Terraces = { (14, 27, 0.3f), (32, 43, 1.9f), (48, 59, 3.5f), (64, 76, 5.1f) };

        static void WetanGrounds()
        {
            Land.Level(Rect.MinMaxRect(98, 0, 199, 14), 0);
            Land.Level(Rect.MinMaxRect(214, -26, 298, 54), 0.2f);
            Land.Level(Rect.MinMaxRect(122, 87, 164, 100), 8, 13);
            foreach (var (south, north, height) in Terraces) Land.Level(Rect.MinMaxRect(121, south, 167, north), height, 5);
            // The path climbs evenly, gentle enough for the people and the spirits to follow.
            for (int i = 1; i < Terraces.Length; i++)
                Land.Ramp(new Vector2[] { new(143.5f, Terraces[i - 1].north), new(143.5f, Terraces[i].south) }, Terraces[i - 1].height, Terraces[i].height, 2.4f, 0.8f);
            Land.Crater(Kawah, KawahRadius, 9, Pilgrims);
            Land.Pool(new Vector2(Kawah.x, Kawah.y + 14), new Vector2(18, 11), 2.2f);
            Water(Kawah.x - 24, Kawah.y - 2, Kawah.x + 24, Kawah.y + 28, "Air Kawah");

            Land.Level(Rect.MinMaxRect(186, 139, 250, 172), 12.5f, 3);
            Land.Pool(new Vector2(214, 128), new Vector2(11, 8), 2);
            Land.Stream(Tanduy, 4.6f, 2);
            Land.Level(Rect.MinMaxRect(212, 139, 216, 172), 11.6f, 1.3f);
            Land.Ramp(Climb, 0.2f, 12.5f, 1.8f, 5);
            for (int i = 2; i < Tanduy.Length; i++)
                Water(Mathf.Min(Tanduy[i - 1].x, Tanduy[i].x) - 6, Tanduy[i].y, Mathf.Max(Tanduy[i - 1].x, Tanduy[i].x) + 6, Tanduy[i - 1].y);
            Water(200, Tanduy[1].y, 228, 137);
            Slab("Air", 211, 138.6f, 217, 172, 12.15f, "Air", 6, false, 0.05f);
            Land.Stream(new Vector2[] { new(239.4f, -14.3f), new(240.6f, -13.7f) }, 1.7f, 0.9f);
            Water(237, -17, 243, -11);

            foreach (var way in new[] { EastRoad, Terraced, Upstream, Climb, ToPool, Pilgrims }) Land.Trail(way, 1.5f);
            Land.Tread(214, 4, 226, 10);
            foreach (var (south, north, _) in Terraces) Land.Tread(126, south + 1, 163, north - 1, 2.6f);
            Land.Tread(258, -19, 278, -1, 3);
            Land.Tread(243, 13, 257, 27, 1.5f);
        }

        /// <summary>Everything people built or set up east of the capital.</summary>
        static void Wetan()
        {
            Kuta(99, -46, 101.2f, 3.2f, 3.2f);
            Kuta(99, 10.8f, 101.2f, 72, 3.2f);
            Kuta(98.4f, 1.6f, 101.8f, 3.4f, 4.6f);
            Kuta(98.4f, 10.6f, 101.8f, 12.4f, 4.6f);
            Regol(100.1f, 7, 11.6f, 4.6f, true);
            foreach (int side in new[] { -1, 1 })
            {
                Torch(103.6f, 7 + side * 4.8f);
                Umbul(106, 7 + side * 5, side < 0 ? "Umbul maroon" : "Umbul kuning");
            }
            LemburPasir();
            CiTanduy();
            KarangKamulyan();
            Crater();
        }

        static void LemburPasir()
        {
            foreach (var (model, x, z, facing) in new[]
            {
                ("Saung1", 128f, 20.5f, 90f), ("Bale", 156f, 20.5f, 270f),
                ("Saung2", 129f, 37.5f, 180f), ("Saung1", 158f, 37.5f, 180f),
                ("Saung1", 129f, 53.5f, 180f), ("Kubo", 157f, 53.5f, 180f),
                ("Saung2", 131f, 70f, 180f), ("Leuit", 151f, 70.5f, 180f), ("Leuit", 157f, 70.5f, 180f), ("Leuit", 163f, 70.5f, 180f),
            }) Put(model, x, z, facing);
            // Stone kerbs hold the terraces, open where the path climbs.
            foreach (var (south, _, height) in Terraces)
            {
                if (height < 1) continue;
                Slab("Kuta", 121, south - 0.9f, 140.4f, south, height + 0.12f, "Kuta", 3, true, 2.6f);
                Slab("Kuta", 146.6f, south - 0.9f, 167, south, height + 0.12f, "Kuta", 3, true, 2.6f);
                foreach (float x in new[] { 139.6f, 147.4f }) Torch(x, south + 0.9f);
            }
            Fence(121, 14.4f, 139, 14.4f);
            Fence(148, 14.4f, 167, 14.4f);
            foreach (var (x, z) in new[] { (133.6f, 23.6f), (151f, 40.6f), (135f, 56.6f), (138f, 72f) }) Household(x, z);
            foreach (var (x, z) in new[] { (128f, 20.5f), (158f, 37.5f), (131f, 70f) }) Smoke(x, z, 6.2f);
            foreach (var (x, z) in new[] { (150f, 24f), (147.6f, 18f), (136f, 41f), (150f, 57f) }) Hen(x, z);
            foreach (var (x, z) in new[] { (122.4f, 25f), (166f, 25.4f), (122.6f, 42f), (166f, 42f), (122.4f, 58f), (166.4f, 57.6f), (122.8f, 75f) })
                Put("Pisang", x, z, Between(0, 360), Solid.Trunk, 0, Between(0.8f, 1.1f));
            Put("Pohon", 164, 20, 70, Solid.Trunk, 0, 0.8f);
            Put("Pedati", 151, 16.4f, 80, Solid.Box);
            Put("Munding", 112, 18, 130, Solid.Box);
            Hide(137, 25, 6, 3);
            Hide(152, 42, 6, 3);
            Hide(138, 58, 5, 3);
        }

        static void CiTanduy()
        {
            Put("Sasak", 206, 7, 0, Solid.None, -0.15f - Land.At(206, 7));
            // The bamboo floor sags and is full of gaps; feet go over plain boards that follow it.
            var floor = new GameObject("Lantai sasak");
            floor.transform.SetParent(world, false);
            floor.transform.position = new Vector3(206, 0, 7);
            for (float x = -7; x <= 7; x += 2) Solidify(floor, new Vector3(x, 0.24f * x * x / 49 - 0.03f, 0), new Vector3(2.1f, 0.3f, 1.7f));
            foreach (int side in new[] { -1, 1 }) Solidify(floor, new Vector3(0, 0.7f, side * 0.95f), new Vector3(15, 1.2f, 0.12f));
            foreach (float x in new[] { 197f, 215f })
                foreach (int side in new[] { -1, 1 }) Torch(x, 7 + side * 2.2f);
            Moor(203.4f, 22, 95);

            // The step in the land is dressed with rock, left open west of the fall for the leap into the hay.
            foreach (var (model, x, z, facing, size, sunk) in new[]
            {
                ("Karang1", 206.8f, 139.6f, 180f, 1.35f, 0.8f), ("Karang2", 220.6f, 138.8f, 170f, 1.75f, 0.9f), ("Karang1", 228f, 140.6f, 160f, 1.5f, 1f),
                ("Karang2", 237f, 139.4f, 195f, 1.95f, 1f), ("Karang1", 246f, 141f, 215f, 1.5f, 1.2f), ("Karang2", 188.4f, 138.6f, 150f, 1.7f, 1.2f),
                ("Karang3", 222.6f, 129f, 200f, 0.8f, 0.6f), ("Karang3", 204.4f, 131.4f, 80f, 0.5f, 0.4f), ("Karang2", 250f, 149f, 260f, 1.8f, 1.4f),
            }) Put(model, x, z, facing, Solid.Mesh, -sunk - Land.At(x, z), size);
            foreach (var (x, z, size) in new[] { (210f, 131f, 1.1f), (218.4f, 132f, 1.4f), (212.6f, 126f, 0.8f), (216.4f, 124.4f, 1f), (205f, 112f, 1.3f), (212f, 76f, 1.2f), (200.6f, 52f, 1f), (210.4f, 38f, 0.9f) })
                Put("Batu" + random.Next(1, 4), x, z, Between(0, 360), Solid.Mesh, -0.3f, size);
            Fall(new Vector3(214, 12.12f, 139.2f), 5.4f, 3.9f);
            Smoke(212.6f, 133.6f, -0.2f, 2.2f);
            Smoke(215.6f, 133.4f, -0.2f, 2.2f);
            Hide(192, 118, 6, 5);
            Hide(188, 60, 6, 6);
        }

        /// <summary>A sheet of falling water that leaves the lip and lands a few metres out.</summary>
        static void Fall(Vector3 lip, float width, float reach)
        {
            const int across = 8, down = 24;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            float drop = lip.y - Land.Water;
            for (int j = 0; j <= down; j++)
                for (int i = 0; i <= across; i++)
                {
                    float t = j / (float)down, u = i / (float)across, bulge = Mathf.Sin(u * Mathf.PI) * 0.35f * t;
                    vertices.Add(new Vector3((u - 0.5f) * width * (1 + 0.22f * t), -drop * Mathf.Pow(t, 1.7f), -reach * Mathf.Pow(t, 0.62f) - bulge));
                    uv.Add(new Vector2(u * width, drop * Mathf.Pow(t, 1.7f)));
                    if (i == across || j == down) continue;
                    int a = j * (across + 1) + i, b = a + across + 1;
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            var mesh = new Mesh { name = "Curug", vertices = vertices.ToArray(), uv = uv.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            var go = new GameObject("Curug", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.transform.position = lip;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Materials.Get("Curug");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The named places of the site at Karangkamulyan, Ciamis, brought closer together.</summary>
        static void KarangKamulyan()
        {
            foreach (int side in new[] { -1, 1 })
            {
                Put("Menhir1", 226, 7 + side * 3.6f, 90 + side * 8, Solid.Mesh, -0.3f, 1.9f);
                Put("Menhir3", 229.4f, 7 + side * 4.4f, 70, Solid.Mesh, -0.3f, 1.3f);
                Torch(224, 7 + side * 3.4f);
            }
            // Batu Pangcalikan, the seat: a stepped block of pale stone in a walled court. The bamboo fence is renewed every year.
            Court(244, 14, 256, 26, 1.2f);
            Slab("Pangcalikan", 248, 19, 252, 23, Land.At(250, 21) + 0.35f, "Batu Bodas", 2.4f, true, 0.8f);
            Slab("Pangcalikan", 248.6f, 19.6f, 251.4f, 22.4f, Land.At(250, 21) + 0.68f, "Batu Bodas", 2.4f, true, 0.6f);
            Slab("Pangcalikan", 249.2f, 20.2f, 250.8f, 21.8f, Land.At(250, 21) + 1, "Batu Bodas", 2.4f, true, 0.6f);
            Fence(242.4f, 12.4f, 242.4f, 27.6f);
            Fence(257.6f, 12.4f, 257.6f, 27.6f);
            Fence(242.4f, 27.6f, 257.6f, 27.6f);
            // Sanghyang Bedil, a small room with two standing stones.
            Court(238, 40, 244, 46, 1.4f);
            Put("Menhir2", 240.2f, 43.6f, 20, Solid.Mesh, -0.2f, 1.1f);
            Put("Menhir3", 242, 43, 60, Solid.Mesh, -0.2f);
            // Lambang Peribadatan, the emblem of worship.
            Slab("Kuta", 260.6f, 34.6f, 265.4f, 39.4f, Land.At(263, 37) + 0.3f, "Kuta", 2, true, 0.8f);
            Put("Menhir1", 263, 37, 180, Solid.Mesh, 0.25f, 1.1f);
            foreach (var (x, z) in new[] { (261.4f, 35.4f), (264.6f, 35.4f), (261.4f, 38.6f), (264.6f, 38.6f) }) Put("Batu" + random.Next(1, 4), x, z, Between(0, 360), Solid.None, 0.25f, 0.4f);
            // Panyabungan Hayam, the cockfighting ground under old trees.
            for (int i = 0; i < 14; i++)
            {
                float a = i * 360f / 14 * Mathf.Deg2Rad;
                if (i is 0 or 1 or 13) continue;
                Put("Batu" + (1 + i % 3), 268 + Mathf.Sin(a) * 10.4f, -10 + Mathf.Cos(a) * 9.4f, Between(0, 360), Solid.Mesh, -0.15f, Between(0.6f, 0.95f));
            }
            Put("Beringin", 284, -14, 30, Solid.Trunk, 0, 0.9f);
            Put("Beringin", 252, -20, 200, Solid.Trunk, 0, 0.8f);
            foreach (var (x, z) in new[] { (264f, -6f), (271f, -12f), (266f, -14f) }) Hen(x, z);
            // Cikahuripan, the spring.
            for (int i = 0; i < 11; i++)
            {
                float a = i * 360f / 11 * Mathf.Deg2Rad;
                Put("Batu" + (1 + i % 3), 240 + Mathf.Sin(a) * 3, -14 + Mathf.Cos(a) * 3, Between(0, 360), Solid.None, -0.1f, Between(0.35f, 0.6f));
            }
            Household(236, -10.4f);
            Put("Kubo", 276, 44, 240);
            Smoke(276, 44, 4.6f);
            Household(272.4f, 40.6f);
            Scaffold(233, 31, 1);
            foreach (var (x, z) in new[] { (243f, 9f), (257f, 9f), (258f, 1f), (278f, 1f), (280f, 22f), (290f, 50f), (240f, 37f) }) Torch(x, z);
            foreach (var (x, z) in new[] { (246f, -4f), (281f, -4f), (268f, 24f), (282f, 40f) }) Hide(x, z, 6, 5);
        }

        /// <summary>A low walled court with its opening to the south.</summary>
        static void Court(float x0, float z0, float x1, float z1, float height)
        {
            float top = Land.At((x0 + x1) / 2, (z0 + z1) / 2) + height, middle = (x0 + x1) / 2;
            Kuta(x0, z0, x0 + 0.7f, z1, top);
            Kuta(x1 - 0.7f, z0, x1, z1, top);
            Kuta(x0 + 0.7f, z1 - 0.7f, x1 - 0.7f, z1, top);
            Kuta(x0 + 0.7f, z0, middle - 1.2f, z0 + 0.7f, top);
            Kuta(middle + 1.2f, z0, x1 - 0.7f, z0 + 0.7f, top);
        }

        /// <summary>A pale crater with a warm turquoise lake, dead trees and steam.</summary>
        static void Crater()
        {
            for (int i = 0; i < 42; i++)
            {
                float a = Between(0, 360) * Mathf.Deg2Rad, away = Between(17, 50), x = Kawah.x + Mathf.Sin(a) * away, z = Kawah.y + Mathf.Cos(a) * away;
                if (Wet(x, z) || z > WetanNorth - 2 || x > WetanEast - 2 || Land.Away(Pilgrims, x, z) < 4) continue;
                if (i % 2 == 0) Put("Rangrang" + random.Next(1, 4), x, z, Between(0, 360), Solid.Trunk, -0.3f, Between(0.7f, 1.2f));
                else if (away > 26) Put("Karang" + random.Next(1, 4), x, z, Between(0, 360), Solid.Mesh, -0.9f, Between(0.35f, 0.75f));
                else Put("Batu" + random.Next(1, 4), x, z, Between(0, 360), Solid.Mesh, -0.2f, Between(0.5f, 1.2f));
            }
            foreach (var (x, z) in new[] { (283f, 130f), (290f, 134f), (298f, 131f), (292f, 127f), (268f, 106f), (311f, 112f), (274f, 126f), (306f, 98f) }) Smoke(x, z, -0.2f, 3);
        }

        /// <summary>Woods between the places, clear of roads, water and the crater.</summary>
        static void WetanGroves()
        {
            foreach (var (x, z) in new[] { (200f, 138f), (200f, 130.4f), (233f, 38.6f), (143.5f, 20f), (199f, 17f) }) taken.Add(new Vector3(x, 5, z));
            taken.Add(new Vector3(268, 9, -10));
            bool Free(float x, float z)
            {
                foreach (var way in new[] { EastRoad, Terraced, Upstream, Climb, ToPool, Pilgrims })
                    if (Land.Away(way, x, z) < 3.6f) return false;
                return Land.Away(Tanduy, x, z) > 7 && Vector2.Distance(Kawah, new Vector2(x, z)) > KawahRadius * 1.4f;
            }
            Wood(Free,
                (Rect.MinMaxRect(104, -32, 200, -3), 74), (Rect.MinMaxRect(104, 82, 176, 162), 120), (Rect.MinMaxRect(170, 16, 200, 92), 34), (Rect.MinMaxRect(104, 68, 119, 82), 5),
                (Rect.MinMaxRect(214, 54, 262, 134), 72), (Rect.MinMaxRect(214, -32, 330, -20), 30), (Rect.MinMaxRect(292, -20, 330, 66), 62), (Rect.MinMaxRect(216, -20, 292, 54), 40),
                (Rect.MinMaxRect(188, 146, 256, 162), 24), (Rect.MinMaxRect(320, 66, 331, 160), 14));
            for (float x = East + 8; x < WetanEast; x += 5.5f)
                foreach (int side in new[] { -1, 1 }) Grow("Awi", x + Between(-2, 2), side < 0 ? WetanSouth - Between(3, 9) : WetanNorth + Between(3, 9), Solid.None, Between(0.8f, 1.5f));
            for (float z = WetanSouth; z < WetanNorth; z += 5.5f) Grow(random.Next(3) == 0 ? "Saga" : "Awi", WetanEast + Between(3, 10), z + Between(-2, 2), Solid.None, Between(0.8f, 1.4f));
        }

        static void WetanPeople()
        {
            Stand("WargaB", "Rukmi", 149.4f, 20.6f, 250);
            Stand("WargaA", "Balangan", 246.5f, 9.6f, 250);
            Stand("Pitar", "Pitar", 151.4f, 22.4f, 230).appears = QuestLine.Length;
            Resident("WargaC", "Carry", "Idle", 143.5f, 17, 143.5f, 26);
            Resident("WargaB", "WalkF", "Idle", 137, 39.5f, 151, 39.5f);
            Work("WargaC", "Plant", 110.5f, 40, 90);
            Work("WargaA", "Harvest", 112, 52, 200);
            Work("WargaA", "Sit", 150.6f, 56.4f, 220);
        }

        static void WetanFights()
        {
            const string grunt = "JurigKabut", brute = "JurigButa", caster = "JurigDukun", soldier = "Wadya", tiger = "Maung";
            Zone("Pasir", 144, 42).Add(soldier, 0, 137, 34, 151, 34).Add(soldier, 0, 143, 51, 150, 57).Add(grunt, 0, 136, 40).Add(caster, 0, 143, 68).Add(brute, 0, 143.5f, 53, 140, 36)
                .Add(soldier, 1, 143, 29).Add(soldier, 1, 148, 66).Add(grunt, 1, 138, 56).Add(caster, 1, 152, 40);
            Zone("Curug", 194, 112).Add(tiger, 0, 188, 98, 196, 110).Add(tiger, 0, 201, 122, 194, 116).Add(tiger, 1, 184, 84).Add(tiger, 1, 190, 126);
            Zone("Karang", 266, -4).Add(soldier, 0, 262, -14, 274, -14).Add(soldier, 0, 274, -4, 262, -5).Add(tiger, 0, 268, -10).Add(caster, 0, 256, 2).Add(brute, 0, 279, 12, 268, 4)
                .Add(tiger, 1, 284, -6).Add(soldier, 1, 250, -6).Add(soldier, 1, 276, 16).Add(caster, 1, 264, -18);
            Zone("Kawah", Kawah.x, Kawah.y - 14).Add("Senapati", 0, Kawah.x, Kawah.y - 8);
            Zone("Hulu", 230, 90, true).Add(tiger, 0, 226, 82, 240, 100).Add(grunt, 0, 244, 78);
            Zone("Leuweung Wetan", 150, 124, true).Add(soldier, 0, 140, 118, 160, 128).Add(caster, 0, 150, 134);
        }
    }
}
