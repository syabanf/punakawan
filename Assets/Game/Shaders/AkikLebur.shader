// A body that burns away into mist: holes spread from noise, their edges glow.
Shader "Akik/Lebur"
{
    Properties
    {
        [MainTexture] _BaseMap ("Skin", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _Edge ("Burning edge", Color) = (2, 1, 4, 1)
        _Gone ("Share that is gone", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Langit.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Edge;
                float _Gone;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half3 normal : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 skin = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 p = i.world;
                float left = (Noise(p.xz * 5 + p.y * 7) + Noise(p.xy * 13 + p.z * 3) * 0.5 + Noise(p.zy * 27) * 0.25) / 1.75 - lerp(-0.05, 1, _Gone);
                clip(min(left, skin.a - 0.3));
                half3 n = normalize(i.normal) * (front ? 1 : -1);
                Light sun = GetMainLight();
                half3 colour = skin.rgb * (sun.color * saturate(dot(n, sun.direction)) + SampleSH(n));
                colour = lerp(colour, _Edge.rgb, smoothstep(0.09, 0.015, left) * step(0.001, _Gone));
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
