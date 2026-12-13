#ifndef COZY_AMBIENT_OCCLUSION_INCLUDED
#define COZY_AMBIENT_OCCLUSION_INCLUDED

// Set by the Sky Controller. Shader globals start at 0, so without a Sky Controller the lightmap is used
// as baked.
// Darkness: scales how far shaded spots drop below 1, so the darkest spots go to black first while barely
// shaded ones change little.
float _CozyAmbientOcclusionDarkness;
// Spread: raises the occlusion to a power, which pulls light shading further out from corners.
float _CozyAmbientOcclusionSpread;

void CozyDarkenOcclusion_float(float3 Occlusion, out float3 Out)
{
    // Use the brightness only: any tint left in the lightmap would be exaggerated by Darkness.
    float visibility = dot(max(Occlusion, 0.0), float3(0.2126, 0.7152, 0.0722));
    float3 spread = pow(visibility.xxx, 1.0 + max(_CozyAmbientOcclusionSpread, 0.0));
    Out = saturate(1.0 - (1.0 - spread) * (1.0 + max(_CozyAmbientOcclusionDarkness, 0.0)));
}

void CozyDarkenOcclusion_half(half3 Occlusion, out half3 Out)
{
    float3 result;
    CozyDarkenOcclusion_float(Occlusion, result);
    Out = (half3)result;
}

#endif