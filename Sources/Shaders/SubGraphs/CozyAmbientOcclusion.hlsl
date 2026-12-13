#ifndef COZY_AMBIENT_OCCLUSION_INCLUDED
#define COZY_AMBIENT_OCCLUSION_INCLUDED

// Set by the Sky Controller ("Ambient Occlusion Darkness"). Shader globals start at 0, so without a
// Sky Controller the lightmap is used as baked.
float _CozyAmbientOcclusionDarkness;

// Deepens baked ambient occlusion: raising the 0-1 sky visibility to a power above 1 darkens shaded
// spots a lot while open areas (close to 1) stay bright.
void CozyDarkenOcclusion_float(float3 Occlusion, out float3 Out)
{
    Out = pow(max(Occlusion, 0.0), 1.0 + max(_CozyAmbientOcclusionDarkness, 0.0));
}

void CozyDarkenOcclusion_half(half3 Occlusion, out half3 Out)
{
    Out = pow(max(Occlusion, 0.0), 1.0 + max((half)_CozyAmbientOcclusionDarkness, 0.0));
}

#endif
