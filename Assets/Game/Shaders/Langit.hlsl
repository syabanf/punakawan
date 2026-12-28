#ifndef AKIK_LANGIT
#define AKIK_LANGIT
// The sky photograph and a cheap noise, shared by the sky, the water that mirrors it and the mist.
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

half3 Photograph(float3 direction, float rotation, float blur)
{
    float turn = radians(rotation), s, c;
    sincos(turn, s, c);
    float3 d = normalize(float3(c * direction.x - s * direction.z, direction.y, s * direction.x + c * direction.z));
    float2 at = float2(0.5, 1) - float2(atan2(d.z, d.x) * 0.5, acos(d.y)) * INV_PI;
    return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, at, blur).rgb;
}

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}
#endif
