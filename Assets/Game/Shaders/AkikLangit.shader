// The sky behind everything: scattered light, the disc of the sun and the clouds in front of both.
Shader "Akik/Langit"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Atmosfer.hlsl"
            half _Kilat; // lightning, set by Cuaca
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                Light sun = GetMainLight();
                // Four looks around the point smooth the grain of the march.
                float3 side = normalize(float3(d.z, 0, -d.x) + 1e-5) * 0.0016, up = cross(d, side);
                half4 cloud = (Awan(d + side) + Awan(d - side) + Awan(d + up) + Awan(d - up)) * 0.25;
                half3 sky = Langit(d);
                // A little wider than the real one, and darker towards its rim.
                float off = distance(d, sun.direction) / 0.0085;
                sky += sun.color * (14 * sqrt(saturate(1 - off * off)) * (1 - _Hawa.a) * step(0, d.y));
                sky = Terselimut(sky * (1 - cloud.a) + cloud.rgb, d);
                return half4(sky + _Kilat * (0.25 + 1.3 * cloud.a * cloud.a), 1);
            }
            ENDHLSL
        }
    }
}
