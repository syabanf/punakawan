// Pictures that Atmosfer.cs keeps for the sky: light scattered by the air, clouds marched through in depth, and a cube of both for reflections.
// Lengths are kilometres.
Shader "Akik/Hamburan"
{
    Properties { [NoScaleOffset] _Derau ("Cloud noise", 3D) = "grey" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #pragma vertex vert
        #pragma fragment frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Atmosfer.hlsl"
        float3 _Surya;     // towards the sun
        float4 _Ukuran;    // size of the picture being drawn, zw one over it
        float _Cahaya;     // strength of the sun

        static const float Ground = 6360, Top = 6460;
        static const float3 Blue = float3(5.8, 13.6, 33.1) * 1e-3, Ozone = float3(0.65, 1.88, 0.085) * 1e-3;
        static const float Dust = 2.6e-3;

        float4 vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }

        // Distance to a sphere around the centre of the earth, from inside it.
        float Leave(float3 p, float3 d, float radius)
        {
            float b = dot(p, d);
            return -b + sqrt(max(0, b * b - dot(p, p) + radius * radius));
        }

        // Air molecules, dust and ozone at a point.
        float3 Air(float3 p)
        {
            float h = max(length(p) - Ground, 0);
            return float3(exp(-h / 8), exp(-h / 1.2), max(0, 1 - abs(h - 25) / 15));
        }

        float3 Lost(float3 depth) { return Blue * depth.x + Dust * 1.1 * depth.y + Ozone * depth.z; }

        // Sunlight that reaches a point through the air above it.
        float3 Sunlight(float3 p)
        {
            float b = dot(p, _Surya), edge = sqrt(max(0, dot(p, p) - b * b));
            float lit = b > 0 ? 1 : smoothstep(Ground - 12, Ground + 12, edge);
            const int steps = 8;
            float far = Leave(p, _Surya, Top);
            float3 depth = 0;
            for (int i = 0; i < steps; i++)
            {
                float a = i / (float)steps, c = (i + 1) / (float)steps;
                depth += Air(p + _Surya * (far * 0.5 * (a * a + c * c))) * (far * (c * c - a * a));
            }
            return exp(-Lost(depth)) * lit * _Cahaya;
        }

        float Lobe(float g, float along) { return (1 - g * g) / (4 * PI * pow(max(1 + g * g - 2 * g * along, 1e-4), 1.5)); }
        ENDHLSL

        Pass
        {
            Name "Langit"
            HLSLPROGRAM
            half4 frag(float4 at : SV_POSITION) : SV_Target
            {
                float2 uv = at.xy * _Ukuran.zw;
                float turn = (uv.x - 0.5) * TWO_PI, height = uv.y * uv.y * HALF_PI;
                float3 d = float3(sin(turn) * cos(height), sin(height), cos(turn) * cos(height));
                float3 eye = float3(0, Ground + 0.3, 0);
                float far = Leave(eye, d, Top), along = dot(d, _Surya);
                float molecules = 3 / (16 * PI) * (1 + along * along), dust = Lobe(0.76, along);
                const int steps = 28;
                float3 depth = 0, light = 0;
                for (int i = 0; i < steps; i++)
                {
                    float a = i / (float)steps, c = (i + 1) / (float)steps;
                    a *= a; c *= c;
                    float3 p = eye + d * (far * 0.5 * (a + c));
                    float3 air = Air(p) * (far * (c - a));
                    depth += air * 0.5;
                    float3 blue = Blue * air.x, haze = Dust * air.y;
                    // The even part stands for light that has been scattered more than once.
                    light += exp(-Lost(depth)) * Sunlight(p) * (blue * molecules + haze * dust + (blue + haze) * 0.045);
                    depth += air * 0.5;
                }
                return half4(light, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Awan"
            HLSLPROGRAM
            #pragma target 3.5
            TEXTURE3D(_Derau); SAMPLER(sampler_Derau);
            int _Putaran; // counts the domes, so that the grain of each one falls elsewhere
            float4 _Awan; // xy: how far the wind has carried them, z: cover, w: overcast

            static const float Low = 1.4, High = 3.7;
            // A smaller earth brings the far clouds down to the horizon sooner.
            static const float Curve = 1400;

            float Tall(float3 p) { return (length(p + float3(0, Curve, 0)) - Curve - Low) / (High - Low); }

            float Dense(float3 p, float tall, bool fine)
            {
                p.xz += _Awan.xy;
                float region = SAMPLE_TEXTURE3D_LOD(_Derau, sampler_Derau, float3(p.x, 9, p.z) / 34, 0).r;
                float cover = saturate(_Awan.z + (region - 0.5) * 1.1 * (1 - _Awan.w));
                // Flat below and heaped above; under an overcast sky one even sheet.
                float form = smoothstep(0, 0.1, tall) * lerp(smoothstep(1, 0.25, tall), smoothstep(0.7, 0.4, tall), _Awan.w);
                float body = SAMPLE_TEXTURE3D_LOD(_Derau, sampler_Derau, p / 6.3, 0).r * form;
                body = saturate((body - (1 - cover)) / max(cover, 0.01));
                if (!fine || body <= 0) return body;
                float bite = SAMPLE_TEXTURE3D_LOD(_Derau, sampler_Derau, p / 1.45, 0).g * 0.6 + SAMPLE_TEXTURE3D_LOD(_Derau, sampler_Derau, p / 0.52, 0).g * 0.4;
                float eaten = bite * 0.72 * (1 - body);
                return saturate((body - eaten) / (1 - eaten));
            }

            half4 frag(float4 at : SV_POSITION) : SV_Target
            {
                float2 rim = at.xy * _Ukuran.zw * 2 - 1;
                float r = dot(rim, rim);
                if (r > 1.03) return 0;
                r = min(r, 0.985);
                float3 d = normalize(float3(2 * rim.x, 1 - r, 2 * rim.y));

                float3 centre = float3(0, Curve, 0);
                float near = Leave(centre, d, Curve + Low), far = min(Leave(centre, d, Curve + High), near + 14);
                const int steps = 56;
                float stride = (far - near) / steps, t = near + stride * InterleavedGradientNoise(at.xy, _Putaran);
                float along = dot(d, _Surya);
                float3 sun = Sunlight(float3(0, Ground + 2.5, 0)) * (1 - 0.95 * _Awan.w);
                float3 above = Langit(float3(0, 1, 0)) * 1.1, below = Langit(normalize(float3(d.x, 0.1, d.z))) * 0.55;
                float3 light = 0;
                float clear = 1;
                for (int i = 0; i < steps && clear > 0.02; i++, t += stride)
                {
                    float3 p = d * t;
                    float tall = saturate(Tall(p));
                    float dense = Dense(p, tall, true);
                    if (dense <= 0) continue;
                    float shade = 0, last = 0;
                    for (int k = 1; k <= 4; k++)
                    {
                        float out_ = 0.11 * k * k;
                        float3 q = p + _Surya * out_;
                        shade += Dense(q, saturate(Tall(q)), k < 2) * (out_ - last);
                        last = out_;
                    }
                    shade *= 15;
                    // Three rounds of scattering: each reaches deeper and forgets more of its direction.
                    float3 lit = sun * (exp(-shade) * (Lobe(0.72, along) * 0.75 + Lobe(-0.2, along) * 0.4)
                        + exp(-shade * 0.35) * Lobe(0.35, along) * 0.55 + exp(-shade * 0.1) * 0.03);
                    lit += lerp(below, above, tall) * 0.7;
                    float kept = exp(-dense * stride * 16);
                    light += clear * (1 - kept) * lit;
                    clear *= kept;
                }
                float hidden = 1 - clear;
                // Far clouds sink into the haze.
                float haze = 1 - exp(-near * 0.022);
                light = lerp(light, Langit(float3(d.x, max(d.y, 0.03), d.z)) * hidden, haze);
                return half4(light, hidden);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Cermin"
            HLSLPROGRAM
            float _Sisi;
            half4 frag(float4 at : SV_POSITION) : SV_Target
            {
                float2 p = at.xy * _Ukuran.zw * 2 - 1;
                float3 d = _Sisi < 1 ? float3(1, -p.y, -p.x) : _Sisi < 2 ? float3(-1, -p.y, p.x) : _Sisi < 3 ? float3(p.x, 1, p.y)
                    : _Sisi < 4 ? float3(p.x, -1, -p.y) : _Sisi < 5 ? float3(p.x, -p.y, 1) : float3(-p.x, -p.y, -1);
                d = normalize(d);
                half3 land = Langit(float3(0, 1, 0)) * half3(0.3, 0.27, 0.2) + Langit(normalize(float3(d.x, 0.05, d.z))) * 0.12;
                return half4(min(lerp(land, LangitBerawan(d), smoothstep(-0.12, 0.04, d.y)), 6), 1);
            }
            ENDHLSL
        }
    }
}
