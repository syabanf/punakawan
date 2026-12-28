// Air over the finished picture: mist that lies in low ground, light scattered around the sun, and shafts cut by the shadow map.
Shader "Akik/Udara"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Name "Udara"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Langit.hlsl"
            // x: mist density at the ground, y: strength of the shafts. Set by WorldMemory.
            float4 _Udara;

            half4 frag(Varyings i) : SV_Target
            {
                float depth = SampleSceneDepth(i.texcoord);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(i.texcoord, depth, UNITY_MATRIX_I_VP);
                float3 eye = _WorldSpaceCameraPos, ray = world - eye;
                float reach = length(ray);
                float3 d = ray / reach;
                Light sun = GetMainLight();
                half toward = saturate(dot(d, sun.direction));

                // Mist thins with height; summed along the ray in closed form.
                const float fall = 0.17;
                float climb = d.y * fall;
                float path = abs(climb * reach) < 0.001 ? reach : (1 - exp(-climb * reach)) / climb;
                // The drift is read at a middle distance, where neighbouring rays still lie close together.
                float3 middle = eye + d * min(reach, 60) * 0.6;
                float drift = 0.7 + 0.6 * Noise(middle.xz * 0.06 + _Time.y * float2(0.12, 0.05));
                half mist = 1 - exp(-_Udara.x * drift * exp(-max(eye.y, 0) * fall) * max(path - 5, 0));
                mist = min(mist, 0.85);
                half3 colour = (unity_FogColor.rgb + sun.color * pow(toward, 4) * 0.35) * mist;

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                const int steps = 9;
                float far = min(reach, 42), stride = far / steps;
                float along = stride * InterleavedGradientNoise(i.positionCS.xy, 0), open = 0;
                for (int k = 0; k < steps; k++, along += stride)
                    open += MainLightRealtimeShadow(TransformWorldToShadowCoord(eye + d * along));
                // Seen towards the sun, dust lights up.
                half phase = 0.12 + 0.88 * pow(toward, 3);
                colour += sun.color * (_Udara.y * phase * open / steps * far / 42);
                #endif
                return half4(colour, mist);
            }
            ENDHLSL
        }
    }
}
