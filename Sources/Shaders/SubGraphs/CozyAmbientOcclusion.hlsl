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
// Night lights (street lamps marked with Cozy Night Light): their color, already faded in or out by the hour.
// The bake puts them in the lightmap's green channel; black while they are off.
float3 _CozyNightLights;

void CozyDarkenOcclusion_float(float3 Occlusion, out float3 Out)
{
    // The bake puts the sky in the red channel only; green holds the night lights.
    float visibility = max(Occlusion.r, 0.0);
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

// Ambient light and sunlight occlusion in one step, for shaders that do their own lighting instead of using
// the Cozy Lighting subgraph (the terrain). BakedGI: the Baked GI node. With a lightmap it holds the baked
// sky visibility (the bake uses a plain white sky), so the ambient comes from the scene's sky, equator and
// ground colors, darkened by the occlusion. Without a lightmap it is the light probes, used as they are.
void CozyAmbient_float(float3 BakedGI, float3 NormalWS, out float3 Ambient, out float SunOcclusion)
{
#if defined(LIGHTMAP_ON) && !defined(SHADERGRAPH_PREVIEW)
    float3 occlusion;
    CozyDarkenOcclusion_float(BakedGI, occlusion);
    float3 ambient = lerp(SHADERGRAPH_AMBIENT_EQUATOR.rgb, SHADERGRAPH_AMBIENT_SKY.rgb, saturate(NormalWS.y));
    ambient = lerp(ambient, SHADERGRAPH_AMBIENT_GROUND.rgb, saturate(-NormalWS.y));
    Ambient = ambient * occlusion + max(BakedGI.g, 0.0) * _CozyNightLights;
    float3 sun;
    CozySunlightOcclusion_float(occlusion, sun);
    SunOcclusion = sun.x;
#else
    Ambient = BakedGI;
    SunOcclusion = 1.0;
#endif
}

void CozyAmbient_half(half3 BakedGI, half3 NormalWS, out half3 Ambient, out half SunOcclusion)
{
    float3 ambient;
    float sun;
    CozyAmbient_float(BakedGI, NormalWS, ambient, sun);
    Ambient = (half3)ambient;
    SunOcclusion = (half)sun;
}

// The night lights baked in the lightmap's green channel, in their current color. Add it to the ambient light.
void CozyNightLight_float(float3 Lightmap, out float3 Out)
{
#if defined(LIGHTMAP_ON) && !defined(SHADERGRAPH_PREVIEW)
    Out = max(Lightmap.g, 0.0) * _CozyNightLights;
#else
    Out = 0.0;
#endif
}

void CozyNightLight_half(half3 Lightmap, out half3 Out)
{
    float3 result;
    CozyNightLight_float(Lightmap, result);
    Out = (half3)result;
}

#endif