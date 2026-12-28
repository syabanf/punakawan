// The shield of light around Raka: six-sided cells, brightest at the rim.
Shader "Akik/Perisai"
{
    Properties { [HDR] _BaseColor ("Colour", Color) = (0.2, 1, 0.5, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+15" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.view = GetWorldSpaceViewDir(world);
                o.uv = v.uv * float2(22, 12);
                return o;
            }

            // Distance to the edge of the nearest cell: 0 on the edge, 0.5 in the middle.
            float Cell(float2 p)
            {
                const float2 s = float2(1, 1.7320508);
                float2 a = fmod(p, s) - s * 0.5, b = fmod(p + s * 0.5, s) - s * 0.5;
                float2 q = abs(dot(a, a) < dot(b, b) ? a : b);
                return 0.5 - max(dot(q, s * 0.5), q.x);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half rim = pow(1 - saturate(dot(normalize(i.normal), normalize(i.view))), 2.5);
                half edge = smoothstep(0.09, 0.01, Cell(i.uv));
                half wave = 0.5 + 0.5 * sin(i.uv.y * 1.1 - _Time.y * 7);
                return half4(_BaseColor.rgb * (rim * 0.9 + edge * (0.1 + 0.35 * wave + rim)), 0);
            }
            ENDHLSL
        }
    }
}
