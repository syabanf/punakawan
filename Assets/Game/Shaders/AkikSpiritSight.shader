// Mata Batin silhouette: a rim that draws through walls.
Shader "Akik/SpiritSight"
{
    Properties { [HDR] _BaseColor ("Colour", Color) = (1, 0.3, 0.2, 1)
        [Enum(UnityEngine.Rendering.CompareFunction)] _Depth ("Depth test", Float) = 8 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZTest [_Depth]
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Depth;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceNormalizeViewDir(world);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half rim = 1 - saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                return half4(_BaseColor.rgb, 0.25 + 0.75 * rim);
            }
            ENDHLSL
        }
    }
}
