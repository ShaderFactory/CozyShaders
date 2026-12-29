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
// Ambient Brightness of the Sky Controller, relative to its default: 0 = default, 1 = twice as bright, -1 = none.
// The shaders already hold the default itself (their own ambient multiplier of 2).
float _CozyAmbientBrightness;

// Scales the ambient light by the Sky Controller's Ambient Brightness. Night lights are not ambient: add them after.
void CozyAmbientBrightness_float(float3 Ambient, out float3 Out)
{
    Out = Ambient * max(1.0 + _CozyAmbientBrightness, 0.0);
}

void CozyAmbientBrightness_half(half3 Ambient, out half3 Out)
{
    float3 result;
    CozyAmbientBrightness_float(Ambient, result);
    Out = (half3)result;
}

// NormalWS: the mesh's own normal (no normal map), the one the lightmap was baked with.
void CozyDarkenOcclusion_float(float3 Occlusion, float3 NormalWS, out float3 Out)
{
    // The bake puts the sky in the red channel only; green holds the night lights.
    float visibility = max(Occlusion.r, 0.0);
#if defined(LIGHTMAP_ON) && !defined(SHADERGRAPH_PREVIEW)
    // A tilted surface over the ground sees less sky even with nothing near it: a wall sees half of it. Dividing by
    // what an open surface with this tilt sees leaves only the occlusion of corners and contact points. Surfaces
    // facing down keep the wall's value, so ceilings and undersides stay dark.
    visibility = saturate(visibility / (0.5 + 0.5 * saturate(NormalWS.y)));
#endif
    float3 spread = pow(visibility.xxx, max(1.0 + _CozyAmbientOcclusionSpread, 0.05));
    Out = saturate(1.0 - (1.0 - spread) * max(1.0 + _CozyAmbientOcclusionDarkness, 0.0));
}

void CozyDarkenOcclusion_half(half3 Occlusion, half3 NormalWS, out half3 Out)
{
    float3 result;
    CozyDarkenOcclusion_float(Occlusion, NormalWS, result);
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
    CozyDarkenOcclusion_float(BakedGI, NormalWS, occlusion);
    float3 ambient = lerp(SHADERGRAPH_AMBIENT_EQUATOR.rgb, SHADERGRAPH_AMBIENT_SKY.rgb, saturate(NormalWS.y));
    ambient = lerp(ambient, SHADERGRAPH_AMBIENT_GROUND.rgb, saturate(-NormalWS.y));
    CozyAmbientBrightness_float(ambient, ambient);
    Ambient = ambient * occlusion + max(BakedGI.g, 0.0) * _CozyNightLights;
    float3 sun;
    CozySunlightOcclusion_float(occlusion, sun);
    SunOcclusion = sun.x;
#else
    CozyAmbientBrightness_float(BakedGI, Ambient);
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

// ---------------------------------------------------------------- Night light relief
// The lightmap is far coarser than a normal map, so the baked night light (green channel) is right for the
// smooth surface but flat on the fine detail. The Sky Controller sends where the Cozy Night Lights are, so the
// shader can tell which way their light comes from and shade the normal-map detail with it. Only in the
// Material Quality High variant: in Medium and Low the night light stays as baked, and the loop is not compiled.

#define COZY_MAX_NIGHT_LIGHTS 16
// xyz: world position of a Cozy Night Light; w: its range (the Light's Range).
float4 _CozyNightLightPositions[COZY_MAX_NIGHT_LIGHTS];
// How many entries of _CozyNightLightPositions are in use.
float _CozyNightLightCount;
// Strength of the relief: 0 = flat (as baked), 1 = normal, higher exaggerates it. Set by the Sky Controller.
float _CozyNightLightRelief;

// The factor the baked night light is multiplied by: above 1 where the detail faces the lamps more than the
// smooth surface does, below 1 where it faces away, 1 where there is no lamp in range.
float CozyNightLightRelief(float3 PositionWS, float3 NormalWS, float3 SmoothNormalWS)
{
    float3 towardLights = 0.0;
    float totalWeight = 0.0;
    int count = min((int)_CozyNightLightCount, COZY_MAX_NIGHT_LIGHTS);
    [loop]
    for (int index = 0; index < count; index++)
    {
        float4 lamp = _CozyNightLightPositions[index];
        float3 offset = lamp.xyz - PositionWS;
        float distanceSquared = dot(offset, offset);
        float rangeSquared = lamp.w * lamp.w;
        if (distanceSquared >= rangeSquared)
        {
            continue;
        }

        // Closer lamps count more, fading to nothing at their range.
        float weight = 1.0 - distanceSquared / rangeSquared;
        weight *= weight;
        towardLights += offset * rsqrt(max(distanceSquared, 1e-4)) * weight;
        totalWeight += weight;
    }

    float length_ = length(towardLights);
    if (length_ < 1e-4)
    {
        return 1.0;
    }

    float3 lightDirection = towardLights / length_;
    // How much the detail faces the lamps compared with the smooth surface the bake saw: the ratio keeps the
    // overall amount the bake's and adds only the detail. The small offset keeps the far side of a bump from
    // going fully black and stops grazing light from blowing up.
    float detailFacing = saturate(dot(NormalWS, lightDirection));
    float smoothFacing = saturate(dot(SmoothNormalWS, lightDirection));
    float relief = clamp((detailFacing + 0.15) / (smoothFacing + 0.15), 0.0, 2.5);
    // Lamps on opposite sides cancel out: then the direction means little and the relief fades away.
    relief = lerp(1.0, relief, saturate(length_ / max(totalWeight, 1e-4)));
    // Strength pushes the factor away from 1 (or back to it), never below black.
    return max(0.0, 1.0 + (relief - 1.0) * _CozyNightLightRelief);
}

// CozyAmbient plus the night light relief. SmoothNormalWS: the mesh's own normal (no normal map), the one the
// lightmap was baked with. PositionWS: world position.
void CozyAmbientRelief_float(float3 BakedGI, float3 NormalWS, float3 SmoothNormalWS, float3 PositionWS,
    out float3 Ambient, out float SunOcclusion)
{
#if defined(LIGHTMAP_ON) && !defined(SHADERGRAPH_PREVIEW)
    float3 occlusion;
    CozyDarkenOcclusion_float(BakedGI, normalize(SmoothNormalWS), occlusion);
    float3 ambient = lerp(SHADERGRAPH_AMBIENT_EQUATOR.rgb, SHADERGRAPH_AMBIENT_SKY.rgb, saturate(NormalWS.y));
    ambient = lerp(ambient, SHADERGRAPH_AMBIENT_GROUND.rgb, saturate(-NormalWS.y));
    CozyAmbientBrightness_float(ambient, ambient);
    float3 nightLight = max(BakedGI.g, 0.0) * _CozyNightLights;
  #if defined(MATERIAL_QUALITY_HIGH)
    // Skipped where no night light reaches (most of the scene, and everything by day). Neighbouring pixels
    // take the same branch, so the GPU really skips the loop.
    [branch]
    if (dot(nightLight, 1.0) > 1e-4)
    {
        nightLight *= CozyNightLightRelief(PositionWS, normalize(NormalWS), normalize(SmoothNormalWS));
    }
  #endif
    Ambient = ambient * occlusion + nightLight;
    float3 sun;
    CozySunlightOcclusion_float(occlusion, sun);
    SunOcclusion = sun.x;
#else
    CozyAmbientBrightness_float(BakedGI, Ambient);
    SunOcclusion = 1.0;
#endif
}

void CozyAmbientRelief_half(half3 BakedGI, half3 NormalWS, half3 SmoothNormalWS, float3 PositionWS,
    out half3 Ambient, out half SunOcclusion)
{
    float3 ambient;
    float sun;
    CozyAmbientRelief_float(BakedGI, NormalWS, SmoothNormalWS, PositionWS, ambient, sun);
    Ambient = (half3)ambient;
    SunOcclusion = (half)sun;
}

// Night lights for objects without a lightmap (terrain trees, props that are not static). The same bake fills
// the light probes, so their green channel holds the night lights too. Set by the Sky Controller to the night
// light color while the scene has baked light probes, and black otherwise: without a bake the probes hold the
// plain ambient, whose green must not be read as lamp light.
float3 _CozyProbeNightLights;

// The night lights baked in the green channel, in their current color. Add it to the ambient light.
// BakedGI: the Baked GI node, the lightmap with one and the light probes without.
void CozyNightLight_float(float3 BakedGI, out float3 Out)
{
#if defined(SHADERGRAPH_PREVIEW)
    Out = 0.0;
#elif defined(LIGHTMAP_ON)
    Out = max(BakedGI.g, 0.0) * _CozyNightLights;
#else
    Out = max(BakedGI.g, 0.0) * _CozyProbeNightLights;
#endif
}

void CozyNightLight_half(half3 BakedGI, out half3 Out)
{
    float3 result;
    CozyNightLight_float(BakedGI, result);
    Out = (half3)result;
}

#endif