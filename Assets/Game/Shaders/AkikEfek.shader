// Particles drawn without textures. Shape 0: a hot spark, 1: smoke that takes sunlight, 2: a falling leaf, 3: a distant bird.
Shader "Akik/Efek"
{
    Properties
    {
        _Boost ("Brightness", Float) = 1
        [IntRange] _Shape ("Shape", Range(0, 3)) = 0
        _Soft ("Metres of fade against surfaces", Float) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Premultiplied: alpha hides what lies behind, so light alone has alpha 0.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Derau.hlsl"
            #include "Atmosfer.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Boost, _Shape, _Soft;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.colour = v.colour;
                o.uv = v.uv * 2 - 1;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p);
                float gap = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams) - i.positionCS.w;
                half near = saturate(gap / _Soft) * saturate((i.positionCS.w - 0.25) * 2);
                float3 ray = i.world - _WorldSpaceCameraPos;
                half4 air = Hawa(_WorldSpaceCameraPos, normalize(ray), length(ray));
                half open = 1 - air.a;
                Light sun = GetMainLight();
                if (_Shape < 0.5)
                {
                    half core = pow(saturate(1 - r), 3) + 2 * pow(saturate(1 - r * 2.2), 2);
                    return half4(i.colour.rgb * (core * i.colour.a * _Boost * near * open), 0);
                }
                if (_Shape < 1.5)
                {
                    float2 q = p * 1.3 + i.world.xz * 0.7 + i.world.y;
                    half cloud = Noise(q * 1.6 + _Time.y * 0.25) * 0.6 + Noise(q * 3.7 - _Time.y * 0.3) * 0.4;
                    half body = saturate(1 - r) * smoothstep(1 - i.colour.a, 1.35 - i.colour.a, cloud + (1 - r) * 0.55);
                    half3 lit = i.colour.rgb * (SampleSH(half3(p.x * 0.4, 1, 0)) + sun.color * (0.22 + 0.3 * saturate(p.y + cloud - 0.4))) * _Boost;
                    half a = saturate(body * 1.4) * near * min(1, i.colour.a * 2);
                    return half4((lit * open + air.rgb) * a, a);
                }
                if (_Shape < 2.5)
                {
                    half blade = step(abs(p.x), 0.42 * (1 - p.y * p.y)) * (0.75 + 0.25 * step(0.05, abs(p.x)));
                    half3 lit = i.colour.rgb * (SampleSH(half3(0, 1, 0)) + sun.color * 0.55);
                    return half4(lit * blade * i.colour.a, blade * i.colour.a);
                }
                // Two wings that beat, each bird in its own time.
                float beat = sin(_Time.y * 9 + i.colour.g * 60) * 0.55 + 0.1;
                float reach = abs(p.x), curve = abs(p.y - beat * reach * (1.3 - reach * 0.5));
                half wing = step(curve, 0.11 * (1 - reach)) * step(reach, 0.95);
                half a = wing * i.colour.a * open;
                return half4(half3(0.05, 0.05, 0.06) * a, a);
            }
            ENDHLSL
        }
    }
}
