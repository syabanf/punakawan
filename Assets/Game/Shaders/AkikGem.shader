// Polished agate: object-space bands, a view-dependent inner glow and a bright rim.
Shader "Akik/Gem"
{
    Properties
    {
        [MainColor] _BaseColor ("Stone", Color) = (0.2, 0.8, 0.45, 1)
        _BandColor ("Band", Color) = (0.9, 1, 0.85, 1)
        _BandScale ("Band scale", Float) = 22
        _Glow ("Glow", Float) = 0.6
        _Iridescence ("Play of colour", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _BandColor;
            float _BandScale;
            half _Glow;
            half _Iridescence;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionOS = v.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 p = i.positionOS * _BandScale;
                float wobble = sin(p.x * 0.9 + sin(p.y * 0.7) * 1.7) + sin(p.z * 0.8 + p.y * 0.5);
                float band = smoothstep(0.55, 0.95, sin(p.z * 1.6 + p.y * 1.1 + wobble) * 0.5 + 0.5);
                half3 stone = lerp(_BaseColor.rgb, _BandColor.rgb, band * 0.55);
                float facing = saturate(dot(n, view));
                float3 hue = 0.5 + 0.5 * cos(6.283 * (facing * 1.3 + p.y * 0.12 + float3(0.0, 0.33, 0.67)));
                stone = lerp(stone, stone * 0.5 + hue * 0.8, _Iridescence);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 halfway = normalize(sun.direction + view);
                half lit = saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                half3 color = stone * (SampleSH(n) + sun.color * lit);
                color += sun.color * pow(saturate(dot(n, halfway)), 90) * 1.6 * sun.shadowAttenuation;
                color += stone * _Glow * (0.35 + pow(1 - facing, 2.5) * 1.8);
                return half4(MixFog(color, i.fog), 1);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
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
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
