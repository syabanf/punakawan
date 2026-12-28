// Still water: drifting ripples that mirror the photographed sky, a dark mirrored tree line, a sun path, and a shore that turns clear and foams.
Shader "Akik/Air"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sky", 2D) = "grey" {}
        _Rotation ("Sky rotation", Float) = 0
        _Deep ("Deep", Color) = (0.05, 0.13, 0.11, 1)
        _Shallow ("Shallow", Color) = (0.2, 0.3, 0.2, 1)
        _Trees ("Mirrored tree line", Color) = (0.06, 0.09, 0.05, 1)
        _Ripple ("Ripple strength", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Langit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Trees;
                float _Rotation;
                half _Ripple;
            CBUFFER_END

            half _Mendung; // set by Cuaca

            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Surface(float2 p)
            {
                float t = _Time.y;
                return Noise(p * 0.55 + t * float2(0.16, 0.07)) * 0.6 + Noise(p * 1.7 - t * float2(0.1, 0.24)) * 0.26 + Noise(p * 4.9 + t * float2(0.4, -0.2)) * 0.09;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float away = distance(i.world, _WorldSpaceCameraPos);
                const float e = 0.09;
                float middle = Surface(p);
                float2 slope = float2(Surface(p + float2(e, 0)) - middle, Surface(p + float2(0, e)) - middle) / e;
                half3 n = normalize(half3(-slope.x * _Ripple / (1 + away * 0.03), 1, -slope.y * _Ripple / (1 + away * 0.03)));
                half3 view = normalize(_WorldSpaceCameraPos - i.world);

                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float under = max(0, LinearEyeDepth(raw, _ZBufferParams) - i.positionCS.w) * max(view.y, 0.12);

                half3 mirror = reflect(-view, n);
                mirror.y = abs(mirror.y);
                half fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(n, view)), 5);
                half3 sky = lerp(min(Photograph(mirror, _Rotation, 2), 3) * 0.85, unity_FogColor.rgb * 0.8, _Mendung * 0.85);
                half trees = 1 - smoothstep(0.1, 0.3, mirror.y + (Noise(p * 0.3) - 0.5) * 0.16);
                sky = lerp(sky, _Trees.rgb + unity_FogColor.rgb * 0.22, trees * 0.85);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half light = 0.35 + 0.65 * sun.shadowAttenuation;
                half3 glint = sun.color * pow(saturate(dot(mirror, sun.direction)), 340) * 6 * sun.shadowAttenuation;
                half murk = 1 - exp(-under * 1.9);
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, murk) * light;
                half3 colour = lerp(body, sky, fresnel) + glint;
                half foam = smoothstep(0.16, 0.02, under + (middle - 0.5) * 0.14) * smoothstep(0.42, 0.62, Noise(p * 3.1 + _Time.y * 0.3));
                colour = lerp(colour, sun.color * light * 0.7, foam * 0.55);
                half alpha = saturate(max(max(murk, fresnel), foam)) * smoothstep(0, 0.05, under);
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
