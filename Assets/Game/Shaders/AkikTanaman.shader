// Leaves, grass and tree cards: alpha cut, lit from both sides, swaying in the wind. Instanced for the meadow.
Shader "Akik/Tanaman"
{
    Properties
    {
        [MainTexture] _BaseMap ("Leaf", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutoff", Range(0, 1)) = 0.4
        _Sway ("Sway in metres at 1 m height", Float) = 0.05
        _Reach ("Height where sway stops growing", Float) = 3
        _Round ("Blend normals to up", Range(0, 1)) = 0.6
        _Glow ("Light through the leaf", Range(0, 1)) = 0.45
        _Patches ("Colour patches across the land", Range(0, 1)) = 0.3
        _Skirt ("Shade towards the foot of a card", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff, _Round, _Glow, _Patches, _Skirt;
            float _Sway, _Reach;
        CBUFFER_END
        float3 _RakaAt; // set by CameraRig
        float _Embus, _Basah; // the strength of the wind and how wet the world is, set by Cuaca

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 Bend(float3 world)
        {
            float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float height = clamp(world.y - root.y, 0, _Reach);
            float gust = sin(_Time.y * 0.9 + dot(world.xz, float2(0.11, 0.07))) * 0.5 + 0.7;
            float flutter = sin(_Time.y * 3.1 + dot(world.xz, float2(1.7, 2.3))) * 0.35;
            float amount = _Sway * height * (gust + flutter * max(_Embus, 1)) * _Embus;
            world.xz += float2(0.85, 0.5) * amount;
            return world;
        }

        // Dithers away the leaves that hang between the lens and Raka.
        void KeepRakaVisible(float3 world, float2 pixel)
        {
            float3 view = _RakaAt - _WorldSpaceCameraPos, leaf = world - _WorldSpaceCameraPos;
            float reach = length(view);
            float along = dot(leaf, view / reach);
            float aside = length(leaf - view / reach * along);
            float keep = max(saturate((aside - 0.6) / 1.2), saturate((along - reach) / 0.6 + 1));
            keep = min(keep, saturate(length(leaf) - 0.6));
            clip(keep - InterleavedGradientNoise(pixel, 0) * 0.98 - 0.01);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 patchFog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.world = Bend(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normal = normalize(lerp(TransformObjectToWorldNormal(v.normalOS), half3(0, 1, 0), _Round));
                float wide = sin(o.world.x * 0.13 + sin(o.world.z * 0.09) * 2) * sin(o.world.z * 0.11 + 1.3);
                half dry = saturate(wide * 0.5 + 0.5) * _Patches;
                // Neighbouring trees differ a little in brightness and warmth; low leaves stand in the shade of the crown.
                float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float own = frac(sin(dot(floor(root.xz * 2), float2(12.99, 78.23))) * 43758.5);
                float stand = sin(o.world.x * 0.41 + sin(o.world.z * 0.33) * 1.7) * sin(o.world.z * 0.37);
                half shade = (0.8 + 0.4 * own) * (1 + 0.22 * stand * _Skirt) * lerp(1, lerp(0.5, 1, saturate((o.world.y - root.y) / _Reach)), saturate(_Reach / 12));
                half3 tint = lerp(half3(1, 1, 1), half3(1.3, 1.08, 0.62), dry) * lerp(half3(0.94, 1.03, 0.98), half3(1.12, 1, 0.8), own);
                o.patchFog = half4(tint * shade, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                KeepRakaVisible(i.world, i.positionCS.xy);
                half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // Sharpen the edge to one pixel, which alpha to coverage turns into a smooth outline.
                half edge = saturate((leaf.a - _Cutoff) / max(fwidth(leaf.a), 0.0001) + 0.5);
                clip(edge - 0.05);
                half3 albedo = leaf.rgb * _BaseColor.rgb * i.patchFog.rgb * lerp(1, lerp(0.42, 1.08, saturate(i.uv.y)), _Skirt);
                albedo *= 1 - 0.3 * _Basah;
                half3 n = normalize(i.normal);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, 1);
                half facing = dot(n, sun.direction);
                half3 look = normalize(i.world - _WorldSpaceCameraPos);
                half through = saturate(dot(look, sun.direction));
                half lit = saturate(facing) + _Glow * (through * through * 1.5 + 0.3);
                half3 colour = albedo * (sun.color * lit * sun.shadowAttenuation + SampleSH(n));
                // A dull sheen where the sun grazes the blades.
                colour += sun.color * sun.shadowAttenuation * (0.07 + 0.25 * _Basah) * pow(saturate(dot(n, normalize(sun.direction - look))), 22);
                return half4(MixFog(colour, i.patchFog.a), edge);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = Bend(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, _LightDirection, _LightDirection)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.world = Bend(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                KeepRakaVisible(i.world, i.positionCS.xy);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half3 normal : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.world = Bend(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = lerp(TransformObjectToWorldNormal(v.normalOS), half3(0, 1, 0), _Round);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                KeepRakaVisible(i.world, i.positionCS.xy);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return half4(normalize(i.normal), 0);
            }
            ENDHLSL
        }
    }
}
