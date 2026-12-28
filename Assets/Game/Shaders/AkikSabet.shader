// The ribbon a blade leaves behind. u: 0 at the blade, 1 where it fades; v: 0 at the grip, 1 at the tip.
Shader "Akik/Sabet"
{
    Properties { _Boost ("Brightness", Float) = 2.2 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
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
                float _Boost;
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
                half fade = 1 - i.uv.x;
                // Streaks run along the cut and tear open as it ages.
                half streak = Noise(float2(i.uv.x * 3, i.uv.y * 26)) * 0.65 + Noise(float2(i.uv.x * 9, i.uv.y * 60)) * 0.35;
                half body = smoothstep(i.uv.x * 0.9, i.uv.x * 0.9 + 0.35, streak + 0.25 * i.uv.y) * fade;
                half rim = pow(saturate(i.uv.y), 7) * fade * fade;
                half inner = smoothstep(0, 0.45, i.uv.y);
                half3 light = i.colour.rgb * (body * inner * 0.55) + lerp(i.colour.rgb, 1, 0.4) * rim;
                return half4(light * i.colour.a * _Boost, body * inner * i.colour.a * 0.18);
            }
            ENDHLSL
        }
    }
}
