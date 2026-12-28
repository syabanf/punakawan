// Open sea: four long waves, ripples that mirror the photographed sky, light through the crests, foam on crests and along the shore.
Shader "Akik/Laut"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sky", 2D) = "grey" {}
        _Rotation ("Sky rotation", Float) = 0
        _Deep ("Deep", Color) = (0.02, 0.09, 0.13, 1)
        _Shallow ("Shallow", Color) = (0.12, 0.42, 0.42, 1)
        _Shore ("The sea ends north of this line", Float) = -345
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-11" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Langit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow;
                float _Rotation, _Shore;
            CBUFFER_END
            half _Mendung, _Ombak; // overcast sky and the height of the swell; set by Cuaca and Laut

            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 slope : TEXCOORD1; half fog : TEXCOORD2; };

            // Rolling wave: moves a point in a circle and adds to the slope. Waves come in from the south-west.
            void Roll(float2 way, float metres, float height, float2 p, inout float3 shift, inout half2 slope)
            {
                float k = 2 * PI / metres, phase = k * dot(way, p) - sqrt(9.8 * k) * _Time.y, s, c;
                sincos(phase, s, c);
                shift += float3(-way.x * c, s, -way.y * c) * height * float3(0.8, 1, 0.8);
                slope += way * (k * height * c);
            }

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS.xyz);
                float2 p = o.world.xz;
                float3 shift = 0;
                half2 slope = 0;
                Roll(normalize(float2(0.35, 1)), 64, 0.95, p, shift, slope);
                Roll(normalize(float2(-0.25, 1)), 39, 0.55, p, shift, slope);
                Roll(normalize(float2(0.8, 0.7)), 21, 0.3, p, shift, slope);
                Roll(normalize(float2(-0.7, 0.8)), 12, 0.16, p, shift, slope);
                float fade = _Ombak * saturate(1.25 - length(positionOS.xz) / 700);
                o.world += shift * fade;
                o.slope = half3(slope * fade, shift.y * fade);
                o.positionCS = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Ripple(float2 p)
            {
                float t = _Time.y;
                return Noise(p * 0.35 + t * float2(0.3, 0.55)) * 0.62 + Noise(p * 1.1 - t * float2(0.4, -0.5)) * 0.27 + Noise(p * 3.3 + t * float2(0.7, 0.9)) * 0.11;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(_Shore - i.world.z);
                float2 p = i.world.xz;
                float away = distance(i.world, _WorldSpaceCameraPos);
                const float e = 0.14;
                float middle = Ripple(p);
                half2 fine = half2(Ripple(p + float2(e, 0)) - middle, Ripple(p + float2(0, e)) - middle) / e * (0.55 + 0.25 * _Ombak) / (1 + away * 0.012);
                half3 n = normalize(half3(-i.slope.x - fine.x, 1, -i.slope.y - fine.y));
                half3 view = (_WorldSpaceCameraPos - i.world) / away;

                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float under = max(0, LinearEyeDepth(raw, _ZBufferParams) - i.positionCS.w) * max(abs(view.y), 0.1);

                half3 mirror = reflect(-view, n);
                mirror.y = abs(mirror.y) + 0.02;
                half fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(n, view)), 5);
                // Seen flat, waves hide each other and the mirror never closes.
                fresnel = min(fresnel, 0.72);
                half3 sky = lerp(min(Photograph(mirror, _Rotation, 3), 3) * 0.8, unity_FogColor.rgb * 0.75, _Mendung * 0.9);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, 1);
                half3 light = sun.color * (0.25 + 0.75 * saturate(dot(n, sun.direction)) * sun.shadowAttenuation) + SampleSH(half3(0, 1, 0)) * 0.7;
                half murk = 1 - exp(-under * 0.34);
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, murk) * light;
                // Sunlight comes green through a thin crest.
                half crest = saturate(i.slope.z * 0.55);
                half toward = pow(saturate(dot(-view, normalize(sun.direction * half3(1, 0.3, 1)))), 3);
                body += _Shallow.rgb * sun.color * (crest * (0.18 + 0.7 * toward));
                half3 glint = sun.color * pow(saturate(dot(mirror, sun.direction)), 220) * 5 * sun.shadowAttenuation;
                half3 colour = lerp(body, sky, fresnel) + glint;

                // Foam is a net of thin threads that the wind draws out, thicker where a wave breaks. Far off it averages to a pale crest.
                float2 drift = float2(p.x * 0.55, p.y * 0.9) + middle * 1.4;
                half wide = 1 - abs(2 * Noise(drift * 0.7 + _Time.y * 0.12) - 1), thin = 1 - abs(2 * Noise(drift * 2.3 - _Time.y * 0.18) - 1);
                half lace = lerp(pow(wide * 0.55 + thin * 0.45, 3), 0.3, saturate(away / 160));
                half caps = smoothstep(1.1, 3, i.slope.z) * saturate(_Ombak - 0.35);
                // Surf runs up the shore in bands.
                half surf = smoothstep(3.4, 0, under + sin(under * 2.4 + _Time.y * 1.1 + middle * 4) * 0.8);
                half foam = saturate(caps + surf) * saturate(lace * 1.5 + 0.3 * surf + 0.35 * smoothstep(2.4, 4, i.slope.z));
                colour = lerp(colour, light * 0.85, foam * 0.8);
                half alpha = saturate(max(max(1 - exp(-under * 1.3), fresnel), foam)) * smoothstep(0, 0.12, under);
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
