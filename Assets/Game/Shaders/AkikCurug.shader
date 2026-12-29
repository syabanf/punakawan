// A waterfall: strands of white water that slide down the sheet, torn at the sides and thinner near the lip. uv is in metres, y runs down.
Shader "Akik/Curug"
{
    Properties
    {
        _Width ("Width in metres", Float) = 5.4
        _Clear ("Between the strands", Color) = (0.45, 0.6, 0.6, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Derau.hlsl"
            #include "Atmosfer.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Width;
                half4 _Clear;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // The water speeds up on its way down, so the strands stretch.
                float fallen = sqrt(max(i.uv.y, 0) + 0.4) * 2.4 - _Time.y * 2.6;
                float sway = (Noise(float2(i.uv.x * 0.8, fallen * 0.5)) - 0.5) * 0.5;
                float x = i.uv.x + sway;
                half strands = Noise(float2(x * 5, fallen * 0.9)) * 0.5 + Noise(float2(x * 13, fallen * 1.7)) * 0.32 + Noise(float2(x * 29, fallen * 3.1)) * 0.18;
                half white = smoothstep(0.32, 0.72, strands + saturate(i.uv.y * 0.02));
                half side = min(i.uv.x, _Width - i.uv.x);
                half edge = smoothstep(0, 0.9, side + (strands - 0.5) * 1.1);
                Light sun = GetMainLight();
                half3 light = sun.color * 0.36 + SampleSH(half3(0, 1, 0)) * 0.7;
                half3 colour = lerp(_Clear.rgb * 0.7, half3(0.95, 0.98, 1), white) * light;
                return half4(Berhawa(colour, i.world), edge * lerp(0.5, 0.96, white));
            }
            ENDHLSL
        }
    }
}
