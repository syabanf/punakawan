// A shaft of light drawn on a line. u counts widths along it, v runs across.
Shader "Akik/Sinar"
{
    Properties
    {
        _Boost ("Brightness", Float) = 2
        _Flow ("Widths per second", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Langit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Boost, _Flow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.colour = v.colour;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = frac(_Time.y * 0.01) * 100, u = i.uv.x, v = i.uv.y * 2 - 1;
                // Long streaks race along the shaft, and slower swells push its edge in and out.
                half swell = Noise(float2(u * 0.55 - t * _Flow * 0.6, v * 0.8 + 3));
                half streak = Noise(float2(u * 0.35 - t * _Flow, v * 5 + swell * 1.5)) * 0.6 + Noise(float2(u * 0.9 - t * _Flow * 1.6, v * 13)) * 0.4;
                half r = abs(v) / (0.62 + 0.38 * swell);
                half core = exp(-r * r * 90) * (0.8 + 0.4 * streak);
                half sheath = exp(-r * r * 9) * (0.25 + 1.5 * streak * streak);
                half haze = exp(-r * r * 3) * 0.16;
                // Nothing may reach the border of the ribbon, or its straight edge would show.
                half border = saturate((1 - abs(v)) * 4);
                half3 light = (i.colour.rgb * (sheath + haze) + lerp(i.colour.rgb, 1, 0.8) * core * 2) * _Boost * border;
                return half4(light * i.colour.a, saturate(core + sheath * 0.35) * i.colour.a * border * 0.6);
            }
            ENDHLSL
        }
    }
}
