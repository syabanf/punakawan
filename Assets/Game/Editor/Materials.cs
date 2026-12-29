using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Akik.EditorTools
{
    /// <summary>Turns the Blender material manifests into URP materials and links them to their models.</summary>
    public static class Materials
    {
        const string Folder = "Assets/Game/Materials/", Library = "Assets/Game/Textures/Library/", Poly = "Assets/Game/Textures/PolyHaven/";

        [Serializable]
        class Manifest
        {
            public Entry[] materials;
        }

        [Serializable]
        class Entry
        {
            public string name, map, normal, mode;
            public float[] color;
            public float metallic, smoothness;
        }

        public static Material Get(string name) => AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat");

        static Material Make(string name, string shader)
        {
            var found = Shader.Find(shader) ?? throw new InvalidOperationException("Missing shader " + shader);
            var m = Get(name);
            if (m)
            {
                m.shader = found;
                return m;
            }
            m = new Material(found);
            AssetDatabase.CreateAsset(m, Folder + name + ".mat");
            return m;
        }

        static Material Lit(string name, Color color, float smoothness, string map = null, string normal = null, float metallic = 0)
        {
            var m = Make(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetTexture("_BaseMap", Load(map));
            m.SetTexture("_BumpMap", Load(normal));
            if (Load(normal)) m.EnableKeyword("_NORMALMAP");
            m.enableInstancing = true;
            return m;
        }

        static Texture Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var t = AssetDatabase.LoadAssetAtPath<Texture>(path);
            return t ? t : throw new FileNotFoundException(path);
        }

        static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }

        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            var perModel = new Dictionary<string, List<string>>();
            foreach (var file in Directory.GetFiles("Assets/Game/Editor/Materials", "*.json"))
            {
                var entries = JsonUtility.FromJson<Manifest>(File.ReadAllText(file)).materials;
                foreach (var e in entries) FromLibrary(e);
                perModel[Path.GetFileNameWithoutExtension(file)] = entries.Select(e => e.name).ToList();
            }

            // The muntjac is the deer in a redder coat.
            foreach (var part in new[] { "Head", "Body" })
                Lit("Mencek " + part, new Color(1.08f, 0.84f, 0.68f), 0.25f, AssetDatabase.GetAssetPath(Get("Rusa__Deer_" + part).GetTexture("_BaseMap")));

            // The elders and the village women wear the same batik as Raka, in their own dyes.
            var batik = Get("Raka__KainLereng");
            foreach (var name in new[] { "KiWira", "Prabu", "WargaB" })
            {
                var cloth = Get(name + "__KainPanjang");
                cloth.SetTexture("_BaseMap", batik.GetTexture("_BaseMap"));
                cloth.SetTexture("_BumpMap", batik.GetTexture("_BumpMap"));
                cloth.EnableKeyword("_NORMALMAP");
                cloth.SetFloat("_Smoothness", 0.15f);
                // The dark ground of the pattern takes half of the dye.
                cloth.SetColor("_BaseColor", cloth.GetColor("_BaseColor") * 1.7f);
            }

            Lit("Palette", Color.white, 0.12f, "Assets/Game/Textures/AkikPalette.png");
            Gem("GemHijau", Palette.Hijau, 0);
            Gem("GemMerah", Palette.Merah, 0);
            Gem("GemKalimaya", Palette.Kalimaya, 0.8f);
            Gem("GemPancawarna", Palette.Pancawarna, 0.45f);
            Gem("GemKabut", Palette.Kabut, 0);
            Glow("GlowWarm", Palette.Hex("FFC46B"), 2.2f);
            Glow("GlowEye", Palette.Hex("C9F5EE"), 3);
            Glow("Bolt", Color.white, 1);

            Ground("Batu", "stacked_stone_wall", new Color(1.35f, 1.4f, 1.4f));
            Stone("Cadas", "rock_face_03", "stony_dirt_path", new Color(1.7f, 1.75f, 1.75f), new Color(0.95f, 0.9f, 0.82f), 4.5f, 1.2f);
            Stone("Kuta", "mossy_cobblestone", "forrest_ground_01", new Color(0.95f, 0.98f, 0.96f), new Color(0.8f, 0.95f, 0.6f), 2.3f, 1);
            Stone("Batu Bodas", "rock_face_03", "rock_face_03", new Color(1.55f, 1.55f, 1.5f), new Color(1.55f, 1.55f, 1.5f), 3, 0.8f);
            Make("Air", "Akik/Air");
            var crater = Make("Air Kawah", "Akik/Air");
            crater.SetColor("_Deep", Palette.Hex("5FB7AE"));
            crater.SetColor("_Shallow", Palette.Hex("B9DCCB"));
            crater.SetFloat("_Ripple", 0.14f);
            Make("Laut", "Akik/Laut");
            Make("Curug", "Akik/Curug");
            Make("Udara", "Akik/Udara");
            Make("Medan", "Universal Render Pipeline/Terrain/Lit");
            foreach (var card in new[] { "KartuPohon", "KartuBeringin", "KartuAwi", "KartuPalem", "KartuPisang", "KartuGaharu", "KartuSaga", "KartuLembang" })
            {
                var from = Get(card + "__Kartu");
                Leaf("Rimba " + card, from.GetColor("_BaseColor"), from.GetTexture("_BaseMap"), 0, 1, 0.8f, 0.55f);
                Get("Rimba " + card).SetFloat("_Skirt", 1);
            }
            var grass = Get("KartuJukut__Kartu").GetTexture("_BaseMap");
            Leaf("Rumput", new Color(1.02f, 1.12f, 0.62f), grass, 0.13f, 1, 0.95f, 0.5f);
            Leaf("Padi", new Color(1.75f, 1.45f, 0.62f), grass, 0, 1, 0.95f, 0.3f);
            Lit("Kukumbul", Palette.Red, 0.4f);
            Lit("Kayu", new Color(0.95f, 0.85f, 0.75f), 0.2f, Library + "Saung1_00c.jpg", Library + "Saung1_01n.jpg");

            var soft = SoftDot();
            foreach (var name in new[] { "Particle", "Trail" })
            {
                var m = Make(name, "Universal Render Pipeline/Particles/Unlit");
                if (name == "Particle") m.SetTexture("_BaseMap", soft);
                Transparent(m, name == "Trail");
                m.SetFloat("_Cull", 0);
            }
            Effect("Percik", 0, 2.6f, 0.15f);
            Effect("Asap", 1, 1, 0.7f);
            Effect("Daun", 2, 1, 0.1f);
            Effect("Burung", 3, 1, 0.1f);
            Make("Sabet", "Akik/Sabet");
            Make("Gelombang", "Akik/Gelombang");
            Make("Sinar", "Akik/Sinar");
            Make("Jejak", "Akik/Jejak");
            Make("Perisai", "Akik/Perisai").SetColor("_BaseColor", Palette.Hijau * 1.6f);
            Make("Lebur", "Akik/Lebur").SetColor("_Edge", Palette.Kabut * 5);
            var blow = Make("Kilat Luka", "Akik/SpiritSight");
            blow.SetColor("_BaseColor", (Palette.Cream * 0.4f).Alpha(1));
            blow.SetFloat("_Depth", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            var sight = Make("SpiritSight", "Akik/SpiritSight");
            sight.SetColor("_BaseColor", Palette.Merah * 1.8f);
            foreach (var (name, colour) in new[] { ("Umbul maroon", Palette.Maroon * 1.5f), ("Umbul kuning", Palette.Gold * 0.95f) }) Leaf(name, colour, null, 0.07f, 6, 0.1f, 0);
            Make("Langit", "Akik/Langit");
            Make("Hamburan", "Akik/Hamburan").SetTexture("_Derau", Relief.CloudNoise());
            AssetDatabase.SaveAssets();
            Link(perModel);
        }

        static void Effect(string name, float shape, float boost, float soft)
        {
            var m = Make(name, "Akik/Efek");
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Boost", boost);
            m.SetFloat("_Soft", soft);
        }

        /// <summary>Photographs projected from three sides: walls and rock need no texture layout.</summary>
        static void Stone(string name, string wall, string floor, Color tint, Color floorTint, float metres, float smoothness)
        {
            var m = Make(name, "Akik/Cadas");
            m.SetTexture("_BaseMap", Load(Poly + wall + "_diff.jpg"));
            m.SetTexture("_BumpMap", Load(Poly + wall + "_nor.jpg"));
            m.SetTexture("_FloorMap", Load(Poly + floor + "_diff.jpg"));
            m.SetColor("_BaseColor", tint);
            m.SetColor("_FloorColor", floorTint);
            m.SetFloat("_Metres", metres);
            m.SetFloat("_Masonry", name == "Cadas" ? 0 : 1);
            m.SetFloat("_Smoothness", smoothness);
        }

        static void FromLibrary(Entry e)
        {
            if (e.name.StartsWith("Lawang"))
            {
                Stone(e.name, "castle_brick_02_red", "forrest_ground_01", new Color(1.05f, 0.95f, 0.9f), new Color(0.8f, 0.95f, 0.6f), 2.2f, 1);
                return;
            }
            string Path(string file) => string.IsNullOrEmpty(file) ? null : Library + file;
            // Blender stores linear values; material properties are sRGB.
            var color = new Color(e.color[0], e.color[1], e.color[2], e.color[3]).gamma;
            // The cart was modelled for a much brighter light.
            if (e.name.StartsWith("Pedati")) color = Color.white;
            // Weathered timber and brick instead of the colours of a showroom.
            if (e.name.StartsWith("Baruga")) color = e.name.Contains("thatched") ? new Color(0.72f, 0.66f, 0.58f) : new Color(0.55f, 0.46f, 0.40f);
            if (e.name.StartsWith("Balai")) color = new Color(0.62f, 0.55f, 0.5f);
            if (e.name.StartsWith("Gapura")) color = new Color(1.9f, 1.35f, 1.1f);
            // The mango bark photo is violet.
            if (e.name is "Pohon__Material_002" or "Pohon__Material_004") color = new Color(1.1f, 0.92f, 0.62f);
            if (e.name.StartsWith("Stalagmit")) color = new Color(0.72f, 0.66f, 0.58f);
            bool Is(params string[] models) => models.Any(e.name.StartsWith);
            // The villagers were painted for studio lamps; under a low sun their skin went black.
            if (Is("WargaA__material_0", "WargaC__material_0")) color = new Color(1.5f, 1.42f, 1.35f);
            if (e.name.Contains("__skin4")) color = new Color(0.62f, 0.44f, 0.33f);
            // Scans of wet stone: grey andesite in the sun, or they read as holes in the field.
            if (Is("Batu1", "Batu2", "Batu3")) color = new Color(1.25f, 1.35f, 1.55f);
            if (Is("Karang1", "Karang2", "Karang3")) color = new Color(2, 1.8f, 1.65f);
            // Bleached by the crater rather than burnt.
            if (Is("Rangrang")) color = new Color(2.1f, 1.95f, 1.75f);
            if (Is("Prasasti")) color = new Color(1.9f, 1.95f, 1.85f);
            // Foliage photos are darker than the rest of the world.
            if (Is("Palem", "KartuPalem")) color = new Color(1.7f, 1.75f, 1.3f);
            if (Is("Semak", "Pakis")) color = new Color(1.25f, 1.35f, 0.85f);
            if (Is("KartuSaga")) color = new Color(0.7f, 0.82f, 0.5f);
            if (Is("KartuGaharu")) color = new Color(0.72f, 0.82f, 0.5f);
            if (Is("KartuPohon")) color = new Color(0.6f, 0.68f, 0.45f);
            if (Is("Awi", "KartuAwi")) color = new Color(0.62f, 0.66f, 0.42f);
            if (Is("Saga__Ash")) color = new Color(1.35f, 1.4f, 0.95f);
            if (Is("Gaharu")) color = new Color(0.95f, 0.95f, 0.75f);
            if (Is("Gabus")) color = new Color(1.6f, 1.6f, 1.5f);
            if (Is("KartuLembang")) color = new Color(0.95f, 0.95f, 0.75f);
            if (Is("Lembang", "Teratai")) (color, e.smoothness) = (new Color(0.8f, 0.85f, 0.62f), 0.1f);
            // Hair and fins are cut out too, but they are no leaves.
            bool cut = e.mode == "cutout" && Is("Raka", "Tawes", "Kancra", "Gabus");
            if (!cut && e.mode == "cutout" || Is("Palem", "Pisang", "Pohon__Material_002"))
            {
                bool low = Is("Semak", "Pakis");
                Leaf(e.name, color, Load(Path(e.map)), low ? 0.09f : 0.012f, low ? 1.5f : 12, low ? 0.8f : 0.45f, 0.35f);
                return;
            }
            if (e.mode != "glass" && ModelImport.Characters.Any(who => e.name.StartsWith(who + "__")))
            {
                Person(e, color, Load(Path(e.map)), Load(Path(e.normal)), cut);
                return;
            }
            string photograph = Path(e.map);
            var m = Lit(e.name, color, e.smoothness, photograph, Path(e.normal) ?? (photograph == null ? null : Relief.Normals(photograph)), e.metallic);
            // Metal shines evenly; everything else is smooth where its photograph says so.
            if (photograph != null && e.metallic == 0)
            {
                m.SetTexture("_MetallicGlossMap", Load(Relief.Gloss(photograph)));
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", Mathf.Min(1, e.smoothness * 2));
            }
            if (e.mode == "glass") Transparent(m, false);
            if (cut)
            {
                m.SetFloat("_AlphaClip", 1);
                m.SetFloat("_Cutoff", 0.35f);
                m.SetFloat("_Cull", 0);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = 2450;
            }
            // Walls, roofs and clothes are single sheets: seen from behind they would be holes.
            if (Is("Saung", "Kubo", "Bale", "Leuit", "Lapak", "Balai", "Baruga", "Gapura", "Pedati", "Lembang", "Teratai", "Tebing", "Tihang", "Karangan"))
            {
                m.SetFloat("_Cull", 0);
                // The far side keeps the normals of the near one, which would mirror the sky at full strength.
                m.SetFloat("_EnvironmentReflections", 0);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (Is("Kristal", "Obor"))
            {
                // Both carry their own light, painted into the photograph.
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetTexture("_EmissionMap", Load(Path(e.map)));
                m.SetColor("_EmissionColor", Color.white * (Is("Kristal") ? 0.9f : 0.5f));
            }
            EditorUtility.SetDirty(m);
        }

        /// <summary>Skin, cloth, gold and hair of the people.</summary>
        static void Person(Entry e, Color color, Texture map, Texture normal, bool cut)
        {
            bool Has(params string[] words) => words.Any(e.name.Contains);
            bool cloth = Has("__Kain"), raka = e.name.StartsWith("Raka__"), skin = Has("Kulit", "skin4", "Wolf3D_Skin", "Wolf3D_Body") && !Has("Sapi");
            var m = Make(e.name, "Akik/Tubuh");
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", map);
            m.SetTexture("_BumpMap", normal);
            Switch(m, "_NORMALMAP", normal);
            Switch(m, "_ALPHATEST_ON", cut);
            m.SetFloat("_Smoothness", Has("Bola") ? 0.94f : skin && raka ? 0.42f : e.smoothness);
            m.SetFloat("_Metallic", e.metallic);
            // The villagers are one picture from head to foot, so they get half the blood of real skin.
            m.SetFloat("_Skin", skin || Has("__Golek") && !Has("Rompi", "Gatot", "Hanoman") ? 1 : Has("material_0") ? 0.4f : 0);
            // One picture for skin, leather and gold. How yellow the gold is differs from sculpture to sculpture.
            bool carved = Has("__Golek");
            Switch(m, "_UKIR", carved);
            m.SetFloat("_Ukir", carved ? 1 : 0);
            m.SetFloat("_Emas", Has("Rompi", "Petruk", "Bagong") ? 0.56f : Has("Gatot") ? 0.36f : 0.62f);
            m.SetFloat("_Nyala", Has("Gatot") ? 2.6f : 0);
            m.SetFloat("_Tepi", raka || carved || Has("KulitGolek") ? 1 : 0.4f);
            m.SetFloat("_Sheen", cloth ? 0.8f : Has("Rambut", "Hair", "Gondrong") ? 0.35f : 0);
            // Clothes are single sheets. The far side keeps the normals of the near one, which would mirror the sky at full strength.
            bool sheet = raka && (cloth || cut || Has("Wayang", "Golek"));
            m.SetFloat("_Cull", sheet ? 0 : 2);
            m.SetFloat("_Sky", raka && cloth ? 0 : 1);
            m.renderQueue = cut ? 2450 : -1;
            EditorUtility.SetDirty(m);
        }

        /// <summary>The same material after the fog took its wearer: black and violet, or black and red.</summary>
        public static Material Tainted(Material from, bool elite)
        {
            var m = Make((elite ? "Beureum " : "Hideung ") + from.name, "Akik/Tubuh");
            m.CopyPropertiesFromMaterial(from);
            var tint = from.name.Contains("Kulit") ? elite ? new Color(0.42f, 0.2f, 0.2f) : new Color(0.3f, 0.28f, 0.42f)
                : from.name.Contains("__Kain") ? elite ? new Color(0.75f, 0.1f, 0.08f) : new Color(0.2f, 0.16f, 0.34f)
                : elite ? new Color(0.85f, 0.42f, 0.32f) : new Color(0.5f, 0.48f, 0.62f);
            m.SetColor("_BaseColor", (from.GetColor("_BaseColor") * tint).Alpha(1));
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Switch(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }

        static void Leaf(string name, Color tint, Texture map, float sway, float reach, float round, float patches)
        {
            var m = Make(name, "Akik/Tanaman");
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", map);
            m.SetFloat("_Sway", sway);
            m.SetFloat("_Reach", reach);
            m.SetFloat("_Round", round);
            m.SetFloat("_Patches", patches);
            m.enableInstancing = true;
            m.renderQueue = -1;
            EditorUtility.SetDirty(m);
        }

        static void Gem(string name, Color color, float iridescence)
        {
            var m = Make(name, "Akik/Gem");
            m.SetColor("_BaseColor", color);
            m.SetColor("_BandColor", Color.Lerp(color, Color.white, 0.7f));
            m.SetFloat("_Iridescence", iridescence);
        }

        static void Glow(string name, Color color, float strength) =>
            Make(name, "Universal Render Pipeline/Unlit").SetColor("_BaseColor", color * strength);

        static void Ground(string name, string set, Color tint)
        {
            var m = Lit(name, tint, 1, Poly + set + "_diff.jpg", Poly + set + "_nor.jpg");
            m.SetFloat("_SmoothnessTextureChannel", 1);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }

        static Texture2D SoftDot() => Painted("SoftDot", 64, (u, v) =>
            Color.white.Alpha(Mathf.Pow(Mathf.Clamp01(1 - Vector2.Distance(new Vector2(u, v), Vector2.one * 0.5f) * 2), 1.8f)));

        /// <summary>Shade of a broken cloud cover. It repeats without a seam: four copies of the noise are blended across the sheet.</summary>
        public static Texture2D CloudShadow() => Painted("BayangAwan", 256, (u, v) =>
        {
            float Cloud(float x, float y) => Mathf.PerlinNoise(x * 5 + 40, y * 5 + 40) * 0.6f + Mathf.PerlinNoise(x * 12 + 7, y * 12 + 7) * 0.28f + Mathf.PerlinNoise(x * 27, y * 27) * 0.12f;
            float n = Mathf.Lerp(Mathf.Lerp(Cloud(u, v), Cloud(u - 1, v), u), Mathf.Lerp(Cloud(u, v - 1), Cloud(u - 1, v - 1), u), v);
            float shade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.46f, 0.58f, n));
            return Color.Lerp(Color.white, new Color(0.34f, 0.36f, 0.42f), shade);
        });

        static Texture2D Painted(string name, int size, Func<float, float, Color> paint)
        {
            string path = $"Assets/Game/Textures/{name}.png";
            if (!File.Exists(path))
            {
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        t.SetPixel(x, y, paint((x + 0.5f) / size, (y + 0.5f) / size));
                File.WriteAllBytes(path, t.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Link(Dictionary<string, List<string>> perModel)
        {
            string[] shared = { "Palette", "Cadas", "GemHijau", "GemMerah", "GemKalimaya", "GemPancawarna", "GemKabut", "GlowWarm", "GlowEye" };
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var file in Directory.GetFiles(ModelImport.Models, "*.fbx"))
                {
                    var importer = (ModelImporter)AssetImporter.GetAtPath(file);
                    string model = Path.GetFileNameWithoutExtension(file);
                    var names = shared.AsEnumerable();
                    if (perModel.TryGetValue(model, out var own)) names = names.Concat(own);
                    // The figures of the wayang wear the hero's cloths and gold.
                    if (own != null && model != "Raka" && own.Any(n => n.Contains("Golek"))) names = names.Concat(perModel["Raka"]);
                    foreach (var n in names) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), Get(n));
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }
    }
}
