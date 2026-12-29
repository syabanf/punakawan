using System.IO;
using UnityEditor;
using UnityEngine;

namespace Akik.EditorTools
{
    /// <summary>What a surface needs besides its colour: smoothness, shade in its pits and relief. Scans bring their own; the other photographs are read for it.</summary>
    public static class Relief
    {
        const string Folder = "Assets/Game/Textures/Relief/";

        /// <summary>Puts a scan of the same surface into its photograph: pits darken the colour, and smoothness goes into the alpha.</summary>
        public static void Bake(Texture2D photograph, string scanPath)
        {
            var scan = Read(scanPath);
            var pixels = photograph.GetPixels();
            int width = photograph.width;
            for (int i = 0; i < pixels.Length; i++)
            {
                var s = scan.GetPixelBilinear((i % width + 0.5f) / width, (i / width + 0.5f) / photograph.height);
                pixels[i] *= Mathf.Lerp(0.6f, 1, s.r);
                pixels[i].a = 1 - s.g;
            }
            photograph.SetPixels(pixels);
            photograph.Apply(true);
            Object.DestroyImmediate(scan);
        }

        static Texture2D Read(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        /// <summary>A normal map for a photograph that came without one, from its light and dark at two scales. Returns its path.</summary>
        public static string Normals(string photograph) => Derive(photograph, "_nor", 512, (height, u, v) =>
        {
            const float near = 1f / 512, wide = 4 * near;
            float along = (height(u - near, v, 0) - height(u + near, v, 0)) * 1.3f + (height(u - wide, v, 2) - height(u + wide, v, 2)) * 1.1f;
            float up = (height(u, v - near, 0) - height(u, v + near, 0)) * 1.3f + (height(u, v - wide, 2) - height(u, v + wide, 2)) * 1.1f;
            var n = new Vector3(along, up, 1).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
        });

        /// <summary>Smoothness in the alpha, metal in the red. Hollows are darker than what surrounds them and hold dust; worn edges are brighter and polished.</summary>
        public static string Gloss(string photograph) => Derive(photograph, "_halus", 256, (height, u, v) =>
            new Color(0, 0, 0, Mathf.Clamp(0.5f + (height(u, v, 0) - height(u, v, 4)) * 1.8f, 0.12f, 1)));

        /// <summary>Paints a map from the brightness of a photograph, which the painter reads at a place and a blur. A blur of 1 halves the detail.</summary>
        static string Derive(string photograph, string suffix, int size, System.Func<System.Func<float, float, int, float>, float, float, Color> paint)
        {
            string path = Folder + Path.GetFileNameWithoutExtension(photograph) + suffix + ".png";
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(Folder);
            var from = Read(photograph);
            int own = Mathf.Max(0, Mathf.RoundToInt(Mathf.Log(from.width / (float)size, 2)));
            float Height(float u, float v, int blur) => from.GetPixelBilinear(Mathf.Repeat(u, 1), Mathf.Repeat(v, 1), Mathf.Min(own + blur, from.mipmapCount - 1)).grayscale;
            var to = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) to.SetPixel(x, y, paint(Height, (x + 0.5f) / size, (y + 0.5f) / size));
            File.WriteAllBytes(path, to.EncodeToPNG());
            Object.DestroyImmediate(from);
            Object.DestroyImmediate(to);
            AssetDatabase.ImportAsset(path);
            return path;
        }

        /// <summary>Noise that repeats in every direction. Red: heaps for the body of a cloud. Green: smaller bubbles that eat its edge.</summary>
        public static Texture3D CloudNoise()
        {
            const string path = "Assets/Game/Textures/DerauAwan.asset";
            var found = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
            if (found) return found;
            const int size = 64;
            var pixels = new Color32[size * size * size];
            System.Threading.Tasks.Parallel.For(0, size, z =>
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / size;
                        float soft = Smooth(p, 4) * 0.55f + Smooth(p, 8) * 0.28f + Smooth(p, 16) * 0.17f;
                        float heaps = Bubbles(p, 4) * 0.625f + Bubbles(p, 8) * 0.25f + Bubbles(p, 16) * 0.125f;
                        float body = Mathf.InverseLerp(0.22f, 0.8f, soft * 0.45f + heaps * 0.55f);
                        float edge = Bubbles(p, 6) * 0.6f + Bubbles(p, 12) * 0.28f + Bubbles(p, 24) * 0.12f;
                        pixels[x + size * (y + size * z)] = new Color32((byte)(body * 255), (byte)(Mathf.Clamp01(1 - edge) * 255), 0, 255);
                    }
            });
            var t = new Texture3D(size, size, size, TextureFormat.RG16, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixels32(pixels);
            t.Apply(false);
            AssetDatabase.CreateAsset(t, path);
            return t;
        }

        /// <summary>Three random numbers for a cell, the same again after a whole number of cells.</summary>
        static Vector3 Spot(int x, int y, int z, int cells)
        {
            uint h = (uint)(((x + cells) % cells) * 73856093 ^ ((y + cells) % cells) * 19349663 ^ ((z + cells) % cells) * 83492791 ^ cells * 2654435);
            h = (h ^ h >> 16) * 0x45d9f3b;
            h = (h ^ h >> 16) * 0x45d9f3b;
            h ^= h >> 16;
            return new Vector3(h & 1023, h >> 10 & 1023, h >> 20 & 1023) / 1023f;
        }

        static float Bubbles(Vector3 p, int cells)
        {
            p *= cells;
            int x = (int)p.x, y = (int)p.y, z = (int)p.z;
            float nearest = 9;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                        nearest = Mathf.Min(nearest, (new Vector3(x + i, y + j, z + k) + Spot(x + i, y + j, z + k, cells) - p).sqrMagnitude);
            return 1 - Mathf.Clamp01(Mathf.Sqrt(nearest));
        }

        static float Smooth(Vector3 p, int cells)
        {
            p *= cells;
            int x = (int)p.x, y = (int)p.y, z = (int)p.z;
            float fx = Mathf.SmoothStep(0, 1, p.x - x), fy = Mathf.SmoothStep(0, 1, p.y - y), fz = Mathf.SmoothStep(0, 1, p.z - z);
            float At(int i, int j, int k) => Spot(x + i, y + j, z + k, cells).x;
            float Row(int j, int k) => Mathf.Lerp(At(0, j, k), At(1, j, k), fx);
            return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), fy), Mathf.Lerp(Row(0, 1), Row(1, 1), fy), fz);
        }
    }
}
