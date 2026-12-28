// Rock: photographs projected from three sides, so a sculpted cave needs no texture layout. Lit like URP Lit, lamps included.
Shader "Akik/Cadas"
{
    Properties
    {
        [MainTexture] _BaseMap ("Rock", 2D) = "white" {}
        _BumpMap ("Rock normal", 2D) = "bump" {}
        _FloorMap ("Ground", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _FloorColor ("Ground tint", Color) = (1, 1, 1, 1)
        _Metres ("Metres per tile", Float) = 3
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        [Toggle] _Masonry ("Laid stone, never slanted", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_FloorMap); SAMPLER(sampler_FloorMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _FloorColor;
            float _Metres;
            half _Smoothness, _Masonry;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            half _Basah; // set by Cuaca

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 share = pow(abs(n), 5);
                share /= share.x + share.y + share.z;
                float3 at = i.world / _Metres;
                half3 rock = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, at.zy).rgb * share.x
                    + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, at.xz).rgb * share.y
                    + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, at.xy).rgb * share.z;
                // Larger and smaller copies of the photograph hide its repeat.
                half3 large = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, lerp((at.xy + at.zx) * 0.23, float2(at.x + at.z, at.y) * 0.13, _Masonry) + 0.37).rgb;
                half wide = large.g;
                rock = lerp(rock, large, 0.45 * (1 - _Masonry));
                half ground = smoothstep(0.62, 0.86, n.y);
                half3 floorRock = SAMPLE_TEXTURE2D(_FloorMap, sampler_FloorMap, at.xz).rgb * _FloorColor.rgb;
                half3 albedo = lerp(rock * _BaseColor.rgb, floorRock, ground) * (0.62 + 1.1 * wide);

                albedo = saturate(albedo) * (1 - 0.4 * _Basah);
                half3 bx = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, at.zy));
                half3 by = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, at.xz));
                half3 bz = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, at.xy));
                half strength = 1.3 * (1 - ground * 0.6);
                half3 bent = normalize(n + strength * (half3(0, bx.y, bx.x) * share.x + half3(by.x, 0, by.y) * share.y + half3(bz.x, bz.y, 0) * share.z));

                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.positionCS = i.positionCS;
                input.normalWS = bent;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(bent);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = 1;
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = max(_Smoothness * (0.5 + wide), 0.7 * _Basah * (0.4 + wide));
                s.occlusion = 1;
                s.alpha = 1;
                half4 colour = UniversalFragmentPBR(input, s);
                return half4(MixFog(colour.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(Attributes v) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(v.normalOS), _LightDirection)));
            }
            half4 frag() : SV_Target { return 0; }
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
            float4 vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half4 frag(float4 at : SV_POSITION) : SV_Target { return at.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; half3 normal : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normal), 0); }
            ENDHLSL
        }
    }
}
