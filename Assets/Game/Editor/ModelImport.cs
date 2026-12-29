using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Akik.EditorTools
{
    /// <summary>Import rules for everything Blender exports into Assets/Game.</summary>
    public class ModelImport : AssetPostprocessor
    {
        public const string Models = "Assets/Game/Models/";
        public static readonly string[] Characters =
            { "Raka", "KiWira", "Prabu", "Wadya", "WargaA", "WargaB", "WargaC", "JurigKabut", "JurigButa", "JurigDukun", "DalemKabut", "Hanoman", "GatotKaca", "Pitar" };
        /// <summary>Animals bring their own clips.</summary>
        public static readonly string[] Animals = { "Rusa", "Bagong", "Meri", "Maung", "Kalong" };
        static readonly string[] Looping =
            { "Diam", "Makan", "Jalan", "Lari", "Idle", "Guard", "Walk", "Run", "Sprint", "CrouchIdle", "CrouchWalk", "Cower", "Climb", "Fall", "Perch", "Talk", "AimWalk",
                "Stroll", "WalkF", "Carry", "Listen", "Plant", "Harvest", "Hammer", "Sit", "StaffGuard", "Fists", "Haunt", "Terbang", "Luncur", "Layang", "Tukik", "Sinar", "Perisai" };

        bool Ours => assetPath.StartsWith("Assets/Game/");
        bool Animal => Animals.Contains(System.IO.Path.GetFileNameWithoutExtension(assetPath));
        bool HoldsClips => assetPath == Models + "Raka.fbx";

        public override uint GetVersion() => 16;

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var m = (ModelImporter)assetImporter;
            bool character = Animal || Characters.Contains(System.IO.Path.GetFileNameWithoutExtension(assetPath));
            m.bakeAxisConversion = true;
            m.importCameras = m.importLights = false;
            m.animationType = character ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            m.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            m.importAnimation = HoldsClips || Animal;
            m.animationCompression = ModelImporterAnimationCompression.Optimal;
            m.meshCompression = ModelImporterMeshCompression.Medium;
            // Mesh colliders and the navigation bake read the triangles.
            m.isReadable = !character;
        }

        void OnPreprocessAnimation()
        {
            if (!HoldsClips && !Animal) return;
            var m = (ModelImporter)assetImporter;
            var clips = m.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.name[(c.name.LastIndexOf('|') + 1)..];
                c.loopTime = Looping.Contains(c.name);
            }
            m.clipAnimations = clips;
        }

        /// <summary>Clips keep bone rotations and hip movement only, so each character keeps their own proportions.</summary>
        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!HoldsClips) return;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                bool hips = b.path.EndsWith("/hips");
                if (b.propertyName.StartsWith("m_LocalScale") || b.propertyName.StartsWith("m_LocalPosition") && !hips)
                    AnimationUtility.SetEditorCurve(clip, b, null);
            }
        }

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var t = (TextureImporter)assetImporter;
            bool ground = assetPath.Contains("/PolyHaven/");
            // Everything is downloaded before the game starts, so textures are crunched and relief is kept small.
            t.crunchedCompression = true;
            t.compressionQuality = 60;
            // A tree card that repeats draws the foot of the tree above its crown.
            if (assetPath.Contains("/Kartu")) t.wrapMode = TextureWrapMode.Clamp;
            if (Regex.IsMatch(assetPath, @"_(\d\dn|nor)\.\w+$"))
            {
                t.textureType = TextureImporterType.NormalMap;
                t.maxTextureSize = ground || assetPath.Contains("Raka_") ? 1024 : 512;
            }
            else if (assetPath.EndsWith("AkikPalette.png"))
            {
                t.filterMode = FilterMode.Point;
                t.mipmapEnabled = false;
                t.crunchedCompression = false;
                t.textureCompression = TextureImporterCompression.Uncompressed;
            }
            // Raka's skin fills the screen in conversations; the rest of him gets by with half of it.
            else if (assetPath.Contains("/Raka_")) t.maxTextureSize = assetPath.EndsWith("Raka_00c.jpg") ? 2048 : 1024;
            if (ground) t.anisoLevel = 12;
            if (Scan != null)
            {
                // Smoothness travels in the alpha, which a JPEG lacks: the format has to be asked for.
                var web = t.GetPlatformTextureSettings("WebGL");
                (web.overridden, web.maxTextureSize, web.format, web.compressionQuality) = (true, t.maxTextureSize, TextureImporterFormat.DXT5Crunched, 60);
                t.SetPlatformTextureSettings(web);
            }
            if (assetPath.EndsWith(".png") && !assetPath.Contains("/Relief/")) t.mipMapsPreserveCoverage = true;
        }

        /// <summary>The occlusion, roughness and metal scan that belongs to a photographed surface.</summary>
        string Scan => assetPath.EndsWith("_diff.jpg") ? assetPath.Replace("_diff.jpg", "_arm.jpg") : null;

        void OnPostprocessTexture(Texture2D texture)
        {
            if (Scan == null) return;
            context.DependsOnSourceAsset(Scan);
            Relief.Bake(texture, Scan);
        }
    }
}
