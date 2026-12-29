#ifndef AKIK_ATMOSFER
#define AKIK_ATMOSFER
// The sky that Atmosfer.cs works out, and the air between the eye and the world. Everything that fades with distance or mirrors the sky reads it here.
TEXTURE2D(_PetaLangit); SAMPLER(sampler_PetaLangit);
TEXTURE2D(_AwanTadi); TEXTURE2D(_AwanKini); SAMPLER(sampler_AwanKini);
// rgb: colour of overcast, smoke or the dark of a cave. a: how far it replaces the clear sky. Set by WorldMemory.
float4 _Hawa;
// x: mist density at the ground, y: strength of the shafts, z: thickness of clear air, w: density of fog that fills everything. Set by WorldMemory.
float4 _Udara;
float _AwanGeser; // fades from the last finished cloud picture to the newest

/// Azimuth runs along the picture. Height is squeezed so that half of the rows describe the lowest 22 degrees.
half3 Langit(float3 d)
{
    float2 at = float2(atan2(d.x, d.z) * INV_TWO_PI + 0.5, sqrt(asin(saturate(d.y)) * 2 * INV_PI));
    half3 clear = SAMPLE_TEXTURE2D_LOD(_PetaLangit, sampler_PetaLangit, at, 0).rgb;
    return lerp(clear, _Hawa.rgb * (0.75 + 0.5 * saturate(d.y)), _Hawa.a);
}

/// Light of the clouds, and in alpha how much sky they hide. The dome is seen from below, the horizon on the rim.
half4 Awan(float3 d)
{
    float2 at = d.xz / (1 + max(d.y, 0)) * 0.5 + 0.5;
    return lerp(SAMPLE_TEXTURE2D_LOD(_AwanTadi, sampler_AwanKini, at, 0), SAMPLE_TEXTURE2D_LOD(_AwanKini, sampler_AwanKini, at, 0), _AwanGeser);
}

/// Fog and rain hang in front of the sky as well, thickest at the horizon.
half3 Terselimut(half3 sky, float3 d)
{
    return lerp(_Hawa.rgb, sky, exp(-pow(_Udara.w * min(900, 90 / (max(d.y, 0) + 0.05)), 2)));
}

half3 LangitBerawan(float3 d)
{
    half4 cloud = Awan(d);
    return Terselimut(Langit(d) * (1 - cloud.a) + cloud.rgb, d);
}

/// What the air adds along a ray, and in alpha how much of the view it takes. Blue scatters first, so near hills turn blue and far ones pale.
half4 Hawa(float3 eye, float3 d, float reach)
{
    const float fall = 1.0 / 260;
    float climb = d.y * fall;
    float path = abs(climb * reach) < 0.001 ? reach : (1 - exp(-climb * reach)) / climb;
    half3 kept = exp(-_Udara.z * exp(-max(eye.y, 0) * fall) * path * float3(0.3, 0.55, 1));
    half open = exp(-pow(_Udara.w * reach, 2));
    half3 air = Langit(normalize(float3(d.x, max(d.y, 0.04), d.z)));
    return half4(air * (1 - kept) * open + _Hawa.rgb * (1 - open), 1 - dot(kept, 0.3333) * open);
}

/// For what is drawn after the Udara pass.
half3 Berhawa(half3 colour, float3 world)
{
    float3 ray = world - _WorldSpaceCameraPos;
    float reach = length(ray);
    half4 air = Hawa(_WorldSpaceCameraPos, ray / reach, reach);
    return colour * (1 - air.a) + air.rgb;
}
#endif
