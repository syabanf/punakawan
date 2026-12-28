// People: skin that lets light through at the edge of a shadow, cloth that streams with the wind, both darker and glossier in the rain.
Shader "Akik/Tubuh"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colour", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Cutoff ("Cutoff", Range(0, 1)) = 0.35
        _Skin ("Skin", Range(0, 1)) = 0
        _Sheen ("Cloth sheen", Range(0, 1)) = 0
        _Sky ("Mirrors the sky", Range(0, 1)) = 1
        _Kibar ("Streams in the wind", Range(0, 1)) = 0
        // Sculptures carry skin, leather and gold in one picture; the shader tells them apart by colour.
        [Toggle(_UKIR)] _Ukir ("Sculpture", Float) = 0
        _Emas ("How yellow gold starts", Range(0, 1)) = 0.6
        _Nyala ("Blue light glows", Range(0, 4)) = 0
        _Tepi ("Coloured light on the edges", Range(0, 2)) = 0.4
        _Rompi ("Dye of the leather marked in the vertex colours", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Rompi;
            half _Smoothness, _Metallic, _Cutoff, _Skin, _Sheen, _Sky, _Kibar, _Ukir, _Emas, _Nyala, _Tepi, _Cull;
        CBUFFER_END
        // Petruk's hips, the way down his body, and the air that streams past him. Set by Kain.
        float3 _Pinggang, _Turun, _Angin;
        // How wet the world is. Set by Cuaca.
        half _Basah;
        // Overcast sky. Set by Cuaca.
        half _Mendung;

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR; };

        float3 Stream(float3 world, float3 normal)
        {
            float hang = saturate(dot(world - _Pinggang, _Turun) * 1.5 - 0.02);
            hang *= hang * _Kibar;
            float pace = length(_Angin);
            float3 way = _Angin / max(pace, 0.001);
            float force = saturate(pace / 34);
            float phase = dot(world - _Pinggang, way) * 6.5 - _Time.y * (3 + 15 * force);
            float wave = sin(phase + world.x * 3) * 0.6 + sin(phase * 2.3 + world.z * 5) * 0.4;
            // What blows cloth against the legs is held back by them.
            float against = lerp(0.12, 1, smoothstep(-0.5, 0.3, dot(way, normal)));
            return world + hang * (way * (0.34 * force * against) + normal * (wave * (0.012 + 0.07 * force) + 0.02 * force));
        }

        void Clip(float2 uv)
        {
            #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _UKIR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half fog : TEXCOORD4;
                half vest : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.world = Stream(TransformObjectToWorld(v.positionOS.xyz), o.normal);
                o.positionCS = TransformWorldToHClip(o.world);
                o.tangent = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.vest = v.color.r;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                Clip(i.uv);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half metal = _Metallic, gloss = _Smoothness, flesh = _Skin, cavity = 1, dull = 1;
                half3 glow = 0;
                #if defined(_UKIR)
                half3 seen = sqrt(albedo);
                half most = max(seen.r, max(seen.g, seen.b));
                half yellow = (seen.r - seen.b) / max(most, 0.05);
                half gold = smoothstep(_Emas, _Emas + 0.08, yellow) * smoothstep(0.16, 0.3, most) * step(seen.b, seen.g);
                half hide = 1 - smoothstep(0.16, 0.34, most);
                metal = gold * 0.85;
                gloss = lerp(lerp(0.44, 0.54, hide), 0.74, gold);
                // Black hair and leather mirror only a little of the sky.
                dull = 1 - 0.65 * hide * (1 - gold);
                flesh = _Skin * (1 - gold) * (1 - hide);
                // Dyed leather keeps its folds: only the hue and a little of the light change. White leaves it black.
                half dyed = i.vest * hide * (1 - gold) * saturate((1 - min(_Rompi.r, min(_Rompi.g, _Rompi.b))) * 8);
                albedo = lerp(albedo, _Rompi.rgb * (0.12 + 3 * dot(albedo, 0.333)), dyed);
                albedo *= lerp(1, 1.35, gold);
                glow = albedo * smoothstep(0.35, 0.8, (seen.b - seen.r) / max(most, 0.05)) * smoothstep(0.4, 0.8, most) * _Nyala;
                #endif
                half3 n = normalize(i.normal);
                #if defined(_NORMALMAP)
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                half3 side = cross(n, i.tangent.xyz) * i.tangent.w;
                n = normalize(bump.x * i.tangent.xyz + bump.y * side + bump.z * n);
                // Slopes of the relief lie in each other's shade.
                cavity = lerp(0.45, 1, smoothstep(0.45, 0.97, bump.z));
                #endif
                n = front ? n : -n;
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half3 plain = albedo;
                albedo *= (1 - 0.42 * _Basah * (1 - flesh * 0.75) * (1 - metal)) * cavity;

                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.positionCS = i.positionCS;
                input.normalWS = n;
                input.viewDirectionWS = view;
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(n);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = 1;
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = metal;
                s.smoothness = lerp(gloss, max(gloss, 0.72), _Basah * 0.8);
                // Without a mirror of the sky the occlusion of the ambient light goes with it, so the tint of it is given back below.
                s.occlusion = _Sky * cavity * dull;
                s.alpha = 1;
                half3 colour = UniversalFragmentPBR(input, s).rgb + input.bakedGI * albedo * (1 - _Sky);

                Light sun = GetMainLight(input.shadowCoord, i.world, 1);
                half facing = dot(n, sun.direction), graze = 1 - saturate(dot(n, view));
                // Blood under the skin carries light past the edge of the shadow, and through ears and fingers.
                half3 under = saturate((facing + half3(0.55, 0.22, 0.14)) / (1 + half3(0.55, 0.22, 0.14))) - saturate(facing);
                half through = pow(saturate(dot(-view, sun.direction)), 3) * graze * 0.5;
                colour += flesh * plain * sun.color * (under * lerp(0.35, 1, sun.shadowAttenuation) * 0.55 + half3(1, 0.32, 0.18) * through * sun.shadowAttenuation);
                // Fibres catch light at a grazing angle.
                colour += _Sheen * pow(graze, 4) * (sun.color * saturate(facing * 0.6 + 0.4) * sun.shadowAttenuation * 0.3 + input.bakedGI * 0.35) * (0.35 + plain);
                // A soft lamp over the camera's shoulder and light along the edge keep people readable against the sun and under clouds.
                half3 lamp = half3(0.86, 0.95, 1.05) * (0.2 + 0.4 * _Mendung), high = normalize(view + half3(0, 0.7, 0));
                half shine = pow(saturate(dot(n, high)), lerp(8, 40, s.smoothness)) * (0.15 + 1.6 * metal);
                colour += lamp * cavity * (plain * saturate(dot(n, high) * 0.7 + 0.3) + lerp(0.04, plain, metal) * shine);
                colour += input.bakedGI * pow(graze, 3) * saturate(n.y * 0.5 + 0.6) * (0.15 + plain) * 0.7;
                // A second, tighter shine: oil on skin and polish on leather and gold.
                half3 between = normalize(sun.direction + view);
                colour += sun.color * sun.shadowAttenuation * saturate(facing * 4) * pow(saturate(dot(n, between)), 90) * lerp(0.12 * flesh, 1.4, metal) * lerp(1, plain * 2, metal);
                // Two lamps behind the figure, as on a stage: amber on one side, jade on the other. They dim with the world.
                half3 right = UNITY_MATRIX_V[0].xyz;
                half2 edge = saturate(half2(dot(n, normalize(right * 0.9 - view * 0.55 + half3(0, 0.45, 0))), dot(n, normalize(-right * 0.9 - view * 0.55 + half3(0, 0.25, 0)))));
                edge *= edge * (0.35 + graze);
                half3 stage = half3(1, 0.5, 0.2) * edge.x * 1.5 + half3(0.2, 0.85, 0.55) * edge.y * 0.9;
                colour += _Tepi * cavity * stage * (0.10 + plain * lerp(0.9, 2.2, metal) + 0.25 * gloss * graze * dull) * (0.35 + dot(input.bakedGI, 0.6));
                colour += glow;
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(v.normalOS), world = Stream(TransformObjectToWorld(v.positionOS.xyz), n);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, n, _LightDirection)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(Stream(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { Clip(i.uv); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normal : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(Stream(TransformObjectToWorld(v.positionOS.xyz), o.normal));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { Clip(i.uv); return half4(NormalizeNormalPerPixel(i.normal), 0); }
            ENDHLSL
        }
    }
}
