// A photographed sky with a second layer of clouds that drifts, and haze on the horizon in the colour of the fog.
Shader "Akik/Langit"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panorama", 2D) = "grey" {}
        _Rotation ("Rotation", Range(0, 360)) = 0
        _Exposure ("Exposure", Float) = 1
        _Cover ("Drifting cloud", Range(0, 1)) = 0.45
    }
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
            #include "Langit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Rotation, _Exposure, _Cover;
            CBUFFER_END
            half _Mendung, _Kilat; // how overcast it is, and lightning; set by Cuaca
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            float Cloud(float2 p)
            {
                float2 bend = float2(Noise(p * 0.7), Noise(p * 0.7 + 17)) * 1.4;
                p += bend;
                return Noise(p) * 0.5 + Noise(p * 2.1 + 5) * 0.26 + Noise(p * 4.3 + 9) * 0.15 + Noise(p * 9.1) * 0.09;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                half3 sky = Photograph(d, _Rotation, 0) * _Exposure;
                Light sun = GetMainLight();
                half toward = pow(saturate(dot(d, sun.direction)), 5) * (1 - _Mendung);
                sky = lerp(sky, unity_FogColor.rgb * (0.75 + 0.5 * saturate(d.y)), _Mendung * 0.9);
                float open = lerp(_Cover, 0.9, _Mendung);
                if (d.y > 0.01)
                {
                    float2 at = d.xz / (d.y + 0.16) * 1.5 + _Time.y * float2(0.011, 0.005);
                    float body = Cloud(at), lit = Cloud(at + sun.direction.xz * 0.28);
                    half cover = smoothstep(1 - open, 1 - open + 0.32, body) * smoothstep(0.01, 0.2, d.y);
                    half3 bright = sun.color * (0.42 + 0.9 * toward), shade = lerp(unity_FogColor.rgb, sky, 0.5) * lerp(0.72, 0.42, _Mendung);
                    bright = lerp(bright, unity_FogColor.rgb * 0.95, _Mendung);
                    sky = lerp(sky, lerp(shade, bright, saturate(0.55 + (body - lit) * 3.2)), cover * 0.72);
                    sky += _Kilat * (0.3 + 1.2 * body * body);
                }
                half haze = exp(-max(d.y, 0) * 9);
                half3 horizon = unity_FogColor.rgb + sun.color * toward * 0.28;
                return half4(lerp(sky, horizon, haze * 0.9), 1);
            }
            ENDHLSL
        }
    }
}
