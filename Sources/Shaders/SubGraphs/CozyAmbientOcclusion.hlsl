#ifndef COZY_AMBIENT_OCCLUSION_INCLUDED
#define COZY_AMBIENT_OCCLUSION_INCLUDED

// Set by the Sky Controller. Shader globals start at 0, so without a Sky Controller the lightmap is used
// as baked.
// Darkness: scales how far shaded spots drop below 1 (0 = no occlusion, 1 = as baked, 2 = twice as dark).
// The global holds Darkness - 1, so its default of 0 means "as baked".
float _CozyAmbientOcclusionDarkness;
// Spread: raises the occlusion to the power 1 + Spread. Above 0 the shading reaches further out from corners;
// below 0 (down to -0.95) it pulls back tight into them.
float _CozyAmbientOcclusionSpread;
// On Sunlight: how much of the occlusion also darkens direct sunlight (0 = none, physically correct;
// 1 = all, the painted look where corners stay dark in full sun).
float _CozyAmbientOcclusionOnSunlight;

void CozyDarkenOcclusion_float(float3 Occlusion, out float3 Out)
{
    // Use the brightness only: any tint left in the lightmap would be exaggerated by Darkness.
    float visibility = dot(max(Occlusion, 0.0), float3(0.2126, 0.7152, 0.0722));
    float3 spread = pow(visibility.xxx, max(1.0 + _CozyAmbientOcclusionSpread, 0.05));
    Out = saturate(1.0 - (1.0 - spread) * max(1.0 + _CozyAmbientOcclusionDarkness, 0.0));
}

void CozyDarkenOcclusion_half(half3 Occlusion, out half3 Out)
{
    float3 result;
    CozyDarkenOcclusion_float(Occlusion, result);
    Out = (half3)result;
}

// Takes the output of CozyDarkenOcclusion and returns the factor for direct sunlight.
void CozySunlightOcclusion_float(float3 Occlusion, out float3 Out)
{
    Out = lerp(1.0, Occlusion, saturate(_CozyAmbientOcclusionOnSunlight));
}

void CozySunlightOcclusion_half(half3 Occlusion, out half3 Out)
{
    float3 result;
    CozySunlightOcclusion_float(Occlusion, result);
    Out = (half3)result;
}

#endif