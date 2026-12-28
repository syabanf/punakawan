using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Akik.EditorTools
{
    /// <summary>Render settings for both quality tiers. Browsers get Mobile, the Editor and a desktop build get PC; they share one look.</summary>
    public static class Pipelines
    {
        const string Folder = "Assets/Settings/";

        public static void Set()
        {
            Tier("Mobile", 105, 3, 2048, 1, 0.9f, 0, true);
            Tier("PC", 130, 4, 4096, 4, 1, 1, false);
            AssetDatabase.SaveAssets();
        }

        static void Tier(string name, float shadows, int cascades, int resolution, int samples, float scale, int softness, bool halfOcclusion)
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Folder + name + "_RPAsset.asset");
            pipeline.shadowDistance = shadows;
            pipeline.shadowCascadeCount = cascades;
            pipeline.mainLightShadowmapResolution = resolution;
            pipeline.msaaSampleCount = samples;
            pipeline.renderScale = scale;
            pipeline.supportsCameraDepthTexture = true;
            var fields = new SerializedObject(pipeline);
            fields.FindProperty("m_SoftShadowsSupported").boolValue = true;
            fields.FindProperty("m_SoftShadowQuality").intValue = (int)(softness == 0 ? SoftShadowQuality.Low : SoftShadowQuality.Medium);
            fields.FindProperty("m_ColorGradingMode").intValue = (int)ColorGradingMode.HighDynamicRange;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Folder + name + "_Renderer.asset");
            var occlusion = new SerializedObject(Feature<ScreenSpaceAmbientOcclusion>(renderer, "ScreenSpaceAmbientOcclusion"));
            void Number(string field, float value)
            {
                var p = occlusion.FindProperty("m_Settings." + field);
                if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value > 0;
                else if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
                else p.intValue = (int)value;
            }
            // Laid over the lit picture, so the plant, rock and water shaders need no code of their own for it.
            Number("AfterOpaque", 1);
            Number("Downsample", halfOcclusion ? 1 : 0);
            Number("Source", 0);
            Number("NormalSamples", 1);
            Number("AOMethod", 1);
            Number("Samples", halfOcclusion ? 2 : 1);
            Number("BlurQuality", halfOcclusion ? 1 : 0);
            Number("Intensity", 1.5f);
            Number("Radius", 0.55f);
            Number("Falloff", 70);
            occlusion.ApplyModifiedPropertiesWithoutUndo();

            var air = (FullScreenPassRendererFeature)Feature<FullScreenPassRendererFeature>(renderer, "Udara");
            air.passMaterial = Materials.Get("Udara");
            air.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            air.fetchColorBuffer = false;
            air.requirements = ScriptableRenderPassInput.Depth;
            EditorUtility.SetDirty(air);
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }

        static ScriptableRendererFeature Feature<T>(UniversalRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var found = renderer.rendererFeatures.OfType<T>().FirstOrDefault();
            if (found) return found;
            found = ScriptableObject.CreateInstance<T>();
            found.name = name;
            AssetDatabase.AddObjectToAsset(found, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(found, out _, out long id);
            var data = new SerializedObject(renderer);
            var list = data.FindProperty("m_RendererFeatures");
            var map = data.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = found;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            data.ApplyModifiedPropertiesWithoutUndo();
            return found;
        }
    }
}
