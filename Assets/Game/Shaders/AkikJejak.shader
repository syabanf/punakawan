// The trail behind something fast: threads of vapour that thin out towards the tail. u runs from the head to the tail, v across.
Shader "Akik/Jejak"
{
    Properties { _Boost ("Brightness", Float) = 1.4 }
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
                half across = abs(i.uv.y * 2 - 1), tail = 1 - i.uv.x;
                float t = frac(_Time.y * 0.01) * 100;
                half threads = Noise(float2(i.uv.x * 3 + t * 2, i.uv.y * 9)) * 0.6 + Noise(float2(i.uv.x * 8 + t * 5, i.uv.y * 21)) * 0.4;
                // A trail that sweeps past the lens would cover the picture, so it fades there.
                half a = i.colour.a * pow(saturate(1 - across), 1.6) * tail * smoothstep(0.25, 0.75, threads + 0.35 * tail) * saturate((i.positionCS.w - 1.5) / 5);
                return half4(i.colour.rgb * a * _Boost, a * 0.25);
            }
            ENDHLSL
        }
    }
}
