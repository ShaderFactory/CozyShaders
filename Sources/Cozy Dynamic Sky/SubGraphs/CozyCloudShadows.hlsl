#ifndef COZY_CLOUD_SHADOWS_INCLUDED
#define COZY_CLOUD_SHADOWS_INCLUDED

// Shadows of the sky's clouds on the scene, for shaders that do their own lighting. The Cloud Shadows
// component draws the map around each camera and sets these globals.

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"

TEXTURE2D(_CozyCloudShadowMap);
// World position to the map's 0..1 coordinates, looking along the light.
float4x4 _CozyCloudShadowMatrix;
// 1 while there is a map. Globals start at 0, so scenes without the component have no cloud shadows.
float _CozyCloudShadowEnabled;

// How much of the main light gets through the clouds at a world position: 1 = no cloud in the way.
float CozyCloudShadow(float3 PositionWS)
{
    if (_CozyCloudShadowEnabled <= 0.0)
    {
        return 1.0;
    }

    float2 uv = mul(_CozyCloudShadowMatrix, float4(PositionWS, 1.0)).xy;
    // Outside the map the clamped sampler repeats its border, which holds the average cloud shadow.
    return SAMPLE_TEXTURE2D_LOD(_CozyCloudShadowMap, sampler_LinearClamp, uv, 0).r;
}

#endif
