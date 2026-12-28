// Marks thrown onto whatever ground lies inside a box, read from the depth of the picture, so they follow slopes and stairs.
// Kind 0: a shockwave, 1: a warning that fills up, 2: a scorched patch, 3: the ring under a locked enemy.
Shader "Akik/Gelombang"
{
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Age ("Age", Range(0, 1)) = 0
        _Kind ("Kind", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-5" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Langit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Age, _Kind;
            CBUFFER_END
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half4 frag(float4 at : SV_POSITION) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(at);
                float depth = SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(screen, depth, UNITY_MATRIX_I_VP);
                float3 inside = TransformWorldToObject(world);
                clip(0.5 - abs(inside));
                float2 p = inside.xz * 2;
                float r = length(p), turn = atan2(p.y, p.x);
                half height = 1 - smoothstep(0.25, 0.5, abs(inside.y));
                half grain = Noise(world.xz * 3.1) * 0.6 + Noise(world.xz * 8.3) * 0.4;
                if (_Kind < 0.5)
                {
                    float front = 1 - pow(1 - _Age, 3);
                    half ring = smoothstep(front - 0.13, front, r) * smoothstep(front + 0.03, front, r);
                    half cracks = smoothstep(0.05, 0.01, abs(Noise(float2(turn * 5, r * 2)) - 0.5)) * step(r, front) * (1 - r);
                    half power = (ring * (0.15 + grain * 0.7) + cracks * 0.55) * (1 - _Age) * height;
                    return half4(_BaseColor.rgb * power, 0);
                }
                if (_Kind < 1.5)
                {
                    half edge = smoothstep(0.93, 0.965, r) * smoothstep(1, 0.985, r);
                    half fill = step(r, _Age) * (0.16 + 0.3 * smoothstep(_Age - 0.12, _Age, r));
                    half power = (edge + fill * (0.7 + 0.5 * grain)) * height * saturate(_Age * 8);
                    return half4(_BaseColor.rgb * power, power * 0.25);
                }
                if (_Kind < 2.5)
                {
                    half burn = smoothstep(1, 0.35, r + (grain - 0.5) * 0.8) * height;
                    // Thin glowing cracks that flicker as they cool.
                    half veins = smoothstep(0.045, 0, abs(Noise(world.xz * 1.3) - 0.5)) + 0.7 * smoothstep(0.06, 0, abs(Noise(world.xz * 3.7 + 9) - 0.5));
                    half ember = veins * (0.5 + Noise(world.xz * 5 + _Time.y)) * burn * saturate(1 - _Age * 1.7);
                    half a = burn * 0.72 * saturate((1 - _Age) * 3);
                    return half4(half3(0.02, 0.016, 0.014) * a + _BaseColor.rgb * ember * 0.45, a);
                }
                half dashes = step(0.35, frac((turn + _Time.y * 0.9) * 4 / PI));
                half ring = smoothstep(0.8, 0.86, r) * smoothstep(1, 0.95, r) * dashes * height;
                return half4(_BaseColor.rgb * ring, ring * 0.3);
            }
            ENDHLSL
        }
    }
}
