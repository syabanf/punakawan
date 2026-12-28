using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Akik.EditorTools
{
    /// <summary>One entry point per stage: assets, world, player build.</summary>
    public static class Builder
    {
        [MenuItem("Akik/1 Rebuild assets")]
        public static void Assets()
        {
            Names();
            Materials.Build();
            Prefabs.Build();
        }

        [MenuItem("Akik/2 Rebuild world")]
        public static void World() => WorldBuilder.Build();

        static void Names()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(Layers.Player).stringValue = "Player";
            layers.GetArrayElementAtIndex(Layers.Enemy).stringValue = "Enemy";
            layers.GetArrayElementAtIndex(Layers.Boundary).stringValue = "Boundary";
            tags.ApplyModifiedProperties();
            PlayerSettings.productName = "Punakawan the Game";
            PlayerSettings.companyName = "Akik";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "id.akik.kabutparahyangan");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
        }

        [MenuItem("Akik/3 Build for the web")]
        public static void Web()
        {
            // Switching inside BuildPlayer strips shaders with the lists of the previous target and leaves the screen black.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
                throw new InvalidOperationException("The project has moved to the web target. Run the build once more.");
            }
            WebSettings();
            var report = BuildPipeline.BuildPlayer(new[] { WorldBuilder.ScenePath }, "Build/Web", BuildTarget.WebGL, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build failed with {report.summary.totalErrors} errors");
            Debug.Log($"Built {report.summary.outputPath}, {report.summary.totalSize / 1048576} MB");
        }

        static void WebSettings()
        {
            var target = NamedBuildTarget.WebGL;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.WebGL.template = "PROJECT:Akik";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            // Any static host works, at the price of a slower start where it cannot send Content-Encoding: br.
            PlayerSettings.WebGL.decompressionFallback = true;
            // A damaged save is caught, so exceptions have to work.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.WebGL.initialMemorySize = 512;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;

            Pipelines.Set();
            AssetDatabase.SaveAssets();
        }
    }
}
