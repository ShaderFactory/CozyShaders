#ifndef COZY_CLOUDS_INCLUDED
#define COZY_CLOUDS_INCLUDED

#include "CozyMoon.hlsl"

// Layered sky clouds for the Cozy Dynamic Sky (used by the Sub_CozyClouds subgraph).
//
// The clouds are a stack of flat layers. Every layer is the view direction projected on a ceiling plane (xz / y), a
// bit higher than the layer below it, so the layers drift apart as the view turns. Each layer has its own flat color
// and an edge cut by a hand-painted texture. Seen from the ground the bottom layer is the closest: it covers the ones
// above it, which show where they reach past it.

// Upper bound for the loop, so the compiler knows how far it can go. Layers above it are clamped.
#define COZY_CLOUDS_MAX_LAYERS 32

// Random values for the noise, sent by the Sky Controller (see CloudNoise.cs). Each texel holds the values of the four
// corners of one noise cell, so one read is enough for a spot. It repeats every 256 cells.
TEXTURE2D(_CozyCloudNoiseTexture);
#define COZY_CLOUDS_NOISE_SIZE 256

// Smooth value noise in 0..1.
float CozyCloudsValueNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = p - cell;
    float2 u = f * f * (3.0 - 2.0 * f);
    int2 texel = (int2)cell & (COZY_CLOUDS_NOISE_SIZE - 1);
    float4 corners = LOAD_TEXTURE2D(_CozyCloudNoiseTexture, texel);
    float2 row = lerp(corners.xz, corners.yw, u.x);
    return lerp(row.x, row.y, u.y);
}

// How much smaller the top and bottom layers are than the widest one, in units of density.
#define COZY_CLOUDS_TAPER 0.22
// Height of the widest layer, 0..1. The layers below it shrink toward the bottom, so the cloud has a round underside
// with the higher layers showing around it; the ones above it shrink into a dome.
#define COZY_CLOUDS_WIDEST 0.4

// Flat tones from the shade to the full sunlight of a low sun.
#define COZY_CLOUDS_LIGHT_TONES 3.0
// How many times smaller the painted strokes are inside the clouds (the sunlight, the soft edges of the layers) than
// the ones that cut their outline.
#define COZY_CLOUDS_FINE_STROKES 3.0

// How far the silver lining reaches into the clouds from their outline, in units of density.
#define COZY_CLOUDS_RIM_WIDTH 0.03
// How far into the clouds the sun or moon behind them shines through, in units of density. Past COZY_CLOUDS_RIM_WIDTH
// * 8 the depth is no longer exact, so keep it below that.
#define COZY_CLOUDS_GLOW_DEPTH 0.22
// How strong the silver lining and the light shining through are.
#define COZY_CLOUDS_RIM_LIGHT 1.4
#define COZY_CLOUDS_GLOW_LIGHT 0.3
// The moon's share of both.
#define COZY_CLOUDS_MOON_LIGHT 0.2

// How far toward a low sun the clouds are compared to find the sides turned to it. Wide, to follow the large shape.
#define COZY_CLOUDS_SUN_STEP 0.3

// How much the detail noise slides over the large shape, as a fraction of the drift. This is what slowly changes
// the clouds' outline while they travel; at 0 they keep the same shape forever.
#define COZY_CLOUDS_MORPH 0.05

// One octave of the noise at p: each is about twice as fine as the last.
float CozyCloudsOctave(float2 p, int octave)
{
    // The same as repeating p = p * 2.03 + 17.1 once per octave.
    const float2 scaleOffset[4] =
    {
        float2(1.0, 0.0), float2(2.03, 17.1), float2(4.1209, 51.813), float2(8.365427, 122.28039),
    };
    return CozyCloudsValueNoise(p * scaleOffset[octave].x + scaleOffset[octave].y);
}

// How far inside the edge of a layer this spot is: the cloud's density minus Threshold. The density (0..1) is a large
// shape of four octaves (75%) broken up by a finer detail noise of four more (25%), the way the old graph multiplied
// two Simple Noise nodes. Both drift together with the wind.
// This is the most expensive part of the clouds, so the octaves are added from the strongest to the weakest and the
// rest is skipped as soon as it cannot matter: the result is then only sure to be below Outside or above Inside.
float CozyCloudsDepth(float2 uv, float2 wind, float threshold, float outside, float inside)
{
    float2 shape = uv + wind;
    float2 detail = (uv + wind * (1.0 + COZY_CLOUDS_MORPH)) * 3.1;

    float depth = -threshold;
    depth += CozyCloudsOctave(shape, 0) * 0.4 + CozyCloudsOctave(shape, 1) * 0.2;
    // The other octaves can still add up to 0.4.
    if (depth + 0.4 <= outside || depth >= inside)
    {
        return depth;
    }

    depth += CozyCloudsOctave(detail, 0) * (0.4 / 3.0) + CozyCloudsOctave(shape, 2) * 0.1;
    if (depth + 0.5 / 3.0 <= outside || depth >= inside)
    {
        return depth;
    }

    depth += CozyCloudsOctave(detail, 1) * (0.2 / 3.0) + CozyCloudsOctave(shape, 3) * 0.05;
    if (depth + 0.05 <= outside || depth >= inside)
    {
        return depth;
    }

    return depth + CozyCloudsOctave(detail, 2) * (0.1 / 3.0) + CozyCloudsOctave(detail, 3) * (0.05 / 3.0);
}

// How far the view ray travels, from the ground, to reach the cloud layer at this altitude.
// Curvature 0 is a flat ceiling over the world. Above 0 the layer bends down around a planet of radius
// 25 / Curvature (in the same units as Height), so far clouds shrink toward the horizon instead of
// stretching into streaks; Curvature 1 is a strongly round, dome-like sky.
float CozyCloudsLayerDistance(float viewHeight, float altitude, float curvature)
{
    if (curvature < 0.001)
    {
        return altitude / max(viewHeight, 0.02);
    }
    float r = 25.0 / curvature;
    float b = r * viewHeight;
    return -b + sqrt(b * b + 2.0 * r * altitude + altitude * altitude);
}

// How many Cloud Height units fit in one meter, set by the Cloud Shadows component. With it the clouds stay in
// place over the world while the camera moves, so their shadows on the ground line up with them. Shader globals
// start at 0: without the component the clouds follow the camera.
float _CozyCloudWorldScale;

// The large shape of the clouds alone, without the detail: what gives them a lit and a shaded side.
float CozyCloudsLargeShape(float2 p)
{
    return CozyCloudsValueNoise(p) * 0.7 + CozyCloudsValueNoise(p * 2.03 + 17.1) * 0.3;
}

// Set by the Sky Controller from the Sky Profile: the color of each layer, bottom first.
float4 _CozyCloudLayerColors[COZY_CLOUDS_MAX_LAYERS];
// The light the ground sends back up to the clouds (the Sky Profile's Ambient Ground Color).
float4 _CozyCloudGroundLight;

// Hand-painted texture that cuts the edge of every layer (Cloud Paint Texture of the Sky Profile), in grays:
// strokes lighter than the texture's average push the edge out, darker ones pull it in.
TEXTURE2D(_CozyCloudPaintTexture);
// Unity reads the filter and wrap mode from the name. URP's own sampler_LinearRepeat does not exist in the Shader Graph
// previews, which left them without the clouds.
SAMPLER(sampler_CozyCloudPaint_Linear_Repeat);
// x: strength (0 = plain edges), y: repeats, z: 1 when the texture is imported as sRGB,
// w: 1 when it has mipmaps. Globals start at 0.
float4 _CozyCloudPaint;

// Measures how much of the cloud pattern one pixel covers. Paint: x is which mip of the paint texture to read,
// y its average gray. PixelSharpness: the sharpest layer edge that still covers about one pixel, so far edges do not shimmer. Taken from
// the lowest layer for the whole stack, because the loop over the layers cannot measure it by itself.
void CozyCloudsPixelSize(float3 Origin, float3 Direction, float Height, float Curvature, float Frequency,
    out float2 Paint, out float PixelSharpness)
{
    float altitude = max(max(Height, 0.01) - Origin.y * _CozyCloudWorldScale, 0.01);
    float2 crossing = Origin.xz * _CozyCloudWorldScale
        + Direction.xz * CozyCloudsLayerDistance(Direction.y, altitude, max(Curvature, 0.0));
    float2 uv = crossing * Frequency * 0.35;
    float2 dx = ddx(uv);
    float2 dy = ddy(uv);

    float width, texHeight;
    _CozyCloudPaintTexture.GetDimensions(width, texHeight);
    float2 texels = _CozyCloudPaint.y * float2(width, texHeight);
    float texelsPerPixel = max(length(dx * texels), length(dy * texels));
    // The smallest mip is the texture's average gray. The strokes are measured from there, so a light or dark texture
    // does not make the clouds bigger or smaller.
    Paint = float2(log2(max(texelsPerPixel, 1e-4)), 0.5);
    if (_CozyCloudPaint.x > 0.0 && _CozyCloudPaint.w > 0.5)
    {
        Paint.y = SAMPLE_TEXTURE2D_LOD(_CozyCloudPaintTexture, sampler_CozyCloudPaint_Linear_Repeat, float2(0.5, 0.5), 16.0).r;
        Paint.y = _CozyCloudPaint.z > 0.5 ? pow(saturate(Paint.y), 1.0 / 2.2) : Paint.y;
    }

    // The narrow side of the pixel's footprint: toward the horizon it stretches a lot along the view.
    PixelSharpness = 1.0 / max(min(length(dx), length(dy)), 1e-5);
}

// The painted texture at this spot, measured from its average gray: about -0.5..0.5, 0 without a texture.
float CozyCloudsPaintStroke(float2 uv, int layer, float2 texturePaint)
{
    if (_CozyCloudPaint.x <= 0.0)
    {
        return 0.0;
    }

    // Every layer reads another part of the texture, so the strokes of two layers never line up.
    float2 layerOffset = frac(layer * float2(0.7549, 0.5698));
    float paint = SAMPLE_TEXTURE2D_LOD(_CozyCloudPaintTexture, sampler_CozyCloudPaint_Linear_Repeat, uv * _CozyCloudPaint.y + layerOffset, max(texturePaint.x, 0.0)).r;
    // Undo the sRGB conversion, so the gray that looks like the middle to the painter is the middle here.
    paint = _CozyCloudPaint.z > 0.5 ? pow(saturate(paint), 1.0 / 2.2) : paint;
    return paint - texturePaint.y;
}

// How far the painted strokes move the edge of a layer at this spot, in units of density.
float CozyCloudsPaintOffset(float2 uv, int layer, float2 texturePaint)
{
    return CozyCloudsPaintStroke(uv, layer, texturePaint) * _CozyCloudPaint.x * 0.4;
}

// The same with the smaller strokes used inside the clouds, up to about -1..1.
float CozyCloudsFineStroke(float2 uv, int layer, float2 texturePaint)
{
    texturePaint.x += log2(COZY_CLOUDS_FINE_STROKES);
    return CozyCloudsPaintStroke(uv * COZY_CLOUDS_FINE_STROKES, layer, texturePaint) * saturate(_CozyCloudPaint.x * 2.0) * 1.6;
}

// How much cloud a ray from Origin (world space) finds in one layer, 0..1. Layer 0 is the bottom one.
// Depth: how far inside the layer's edge the ray is, in units of density (0 = on the edge, negative = outside). Only
// exact close to the edge.
// Uv: where the ray crosses the layer.
float CozyCloudsSlice(float3 Origin, float3 Direction, int Layer, int LayerCount, float2 Wind, float Threshold,
    float EdgeWidth, float Thickness, float Height, float Curvature, float Frequency, float2 Paint,
    out float Depth, out float2 Uv)
{
    // 0 = bottom layer, 1 = top layer.
    float height01 = LayerCount > 1 ? Layer / (LayerCount - 1.0) : 0.0;
    // Each layer is a shell at its own altitude: the top of the stack sits Thickness * 0.5 above Height.
    float altitude = max(Height, 0.01) + height01 * max(Thickness, 0.0) * 0.5;
    float3 origin = Origin * _CozyCloudWorldScale;
    altitude = max(altitude - origin.y, 0.01);
    float2 crossing = origin.xz + Direction.xz * CozyCloudsLayerDistance(Direction.y, altitude, max(Curvature, 0.0));
    Uv = crossing * Frequency * 0.35;
    // Away from the widest layer only the cores are left. Growing with the square rounds the cloud.
    float fromWidest = height01 > COZY_CLOUDS_WIDEST
        ? (height01 - COZY_CLOUDS_WIDEST) / (1.0 - COZY_CLOUDS_WIDEST)
        : (COZY_CLOUDS_WIDEST - height01) / COZY_CLOUDS_WIDEST;
    // A single layer has no underside or dome.
    float layerThreshold = Threshold + (LayerCount > 1 ? fromWidest * fromWidest * COZY_CLOUDS_TAPER : 0.0);
    layerThreshold -= CozyCloudsPaintOffset(Uv + Wind, Layer, Paint);
    // Far inside, neither the edge nor the silver lining can tell how deep it is.
    Depth = CozyCloudsDepth(Uv, Wind, layerThreshold, -0.5 * EdgeWidth, max(0.5 * EdgeWidth, COZY_CLOUDS_RIM_WIDTH * 8.0));

    // 0 at the outer side of the edge, 1 at the inner one. The strokes cover the edge little by little, like a dry
    // brush: the light ones first, the dark ones last, with tones in between.
    float across = saturate(Depth / EdgeWidth + 0.5);
    if (across <= 0.0 || across >= 1.0)
    {
        return across;
    }
    float covers = 0.5 - 0.35 * clamp(CozyCloudsFineStroke(Uv + Wind, Layer, Paint), -1.0, 1.0);
    return smoothstep(covers - 0.35, covers + 0.35, lerp(-0.2, 1.2, across));
}

float2 CozyCloudsWind(float Speed, float Time)
{
    return float2(1.0, 0.35) * Time * Speed * 0.01;
}

// How wide the edge of a layer is, in units of density: Contrast 0 is soft, high values cut the layers like paper.
// Never narrower than a pixel.
float CozyCloudsEdgeWidth(float Contrast, float PixelSharpness)
{
    return max(0.12 / (1.0 + max(Contrast, 0.0) * 3.0), 1.0 / max(PixelSharpness, 8.0));
}

// Clouds fade out toward the horizon, where they get too small and dense to read.
float CozyCloudsHorizonFade(float ViewHeight)
{
    return saturate(ViewHeight * 6.0);
}

// The Alpha of CozyClouds_float without its colors: how much the clouds cover what is in Direction, seen from
// Origin (world space). Looking at the sun, it is how much of the sunlight the clouds block at Origin.
float CozyCloudsCover(float3 Origin, float3 Direction, float Layers, float Coverage, float Thickness, float Contrast,
    float Speed, float Height, float Curvature, float Frequency, float Opacity, float Time)
{
    int layerCount = clamp((int)round(Layers), 1, COZY_CLOUDS_MAX_LAYERS);
    float2 wind = CozyCloudsWind(Speed, Time);
    float threshold = 1.0 - saturate(Coverage);
    float2 paint;
    float pixelSharpness;
    CozyCloudsPixelSize(Origin, Direction, Height, Curvature, Frequency, paint, pixelSharpness);
    float edgeWidth = CozyCloudsEdgeWidth(Contrast, pixelSharpness);

    float transmittance = 1.0;
    for (int layer = 0; layer < COZY_CLOUDS_MAX_LAYERS; layer++)
    {
        if (layer >= layerCount || transmittance < 0.01)
        {
            break;
        }

        float depth;
        float2 uv;
        float cloud = CozyCloudsSlice(Origin, Direction, layer, layerCount, wind, threshold, edgeWidth, Thickness, Height,
            Curvature, Frequency, paint, depth, uv);
        transmittance *= 1.0 - cloud;
    }

    return (1.0 - transmittance) * saturate(Opacity) * CozyCloudsHorizonFade(Direction.y);
}

// Henyey-Greenstein phase, scaled so it is about 3 looking straight at the sun (g = 0.7) and close to 0 looking
// away from it. This is what makes thin cloud edges glow when the sun is behind them.
float CozyCloudsForwardScatter(float cosAngle, float g)
{
    float g2 = g * g;
    return (1.0 - g2) / pow(max(1.0 + g2 - 2.0 * g * cosAngle, 1e-4), 1.5) * (1.0 - g) / (1.0 + g);
}

// A color at full brightness: only its hue and saturation, softened toward white by Whiten.
float3 CozyCloudsTint(float3 color, float Whiten)
{
    color = max(color, 0.0);
    color /= max(max(color.r, max(color.g, color.b)), 1e-3);
    return lerp(color, 1.0, Whiten);
}

// The light on one layer while the sun is close to the horizon. The clouds stay white and take the colors around them:
// the sky from above, the horizon from the sides and the ground from below. The sun is a directional light, so only
// the side turned to it goes orange. Facing: N dot L of the cloud's surface and the sun, 0..1.
float3 CozyCloudsLowSunColor(float3 LayerColor, float Height01, float Facing, float3 ZenithColor, float3 HorizonColor,
    float3 LowSunColor)
{
    float3 below = lerp(CozyCloudsTint(HorizonColor, 0.55), CozyCloudsTint(_CozyCloudGroundLight.rgb, 0.55), 0.35);
    float3 ambient = lerp(below * 0.8, CozyCloudsTint(ZenithColor, 0.6) * 0.95, Height01);
    // Where the sun hits, only the brightness of the layer's color counts, so the layers still show inside the lit
    // side. Its hue is left out: blue shade under an orange light would turn olive.
    float brightness = lerp(dot(LayerColor, float3(0.2126, 0.7152, 0.0722)), 1.0, 0.4);
    return lerp(LayerColor * ambient, brightness * LowSunColor, Facing);
}

// N dot L of a layer's surface and a low sun, 0..1, at Uv in the layer (with the wind). The clouds have no real
// surface: they thin out toward their sides, so the side turned to the sun is where the large shape falls on a step
// toward it. The light is painted in a few flat tones like the layers, and the strokes of the painted texture cut the
// edges between them, smaller than the strokes that cut the clouds.
float CozyCloudsFacingSun(float2 Uv, float2 TowardSun, int Layer, float2 Paint)
{
    float slope = (CozyCloudsLargeShape(Uv) - CozyCloudsLargeShape(Uv + TowardSun)) / COZY_CLOUDS_SUN_STEP;
    float facing = slope / sqrt(slope * slope + 0.15);

    facing += CozyCloudsFineStroke(Uv, Layer, Paint);

    float tone = saturate(facing / 0.8) * COZY_CLOUDS_LIGHT_TONES;
    return (floor(tone) + smoothstep(0.42, 0.58, frac(tone))) / COZY_CLOUDS_LIGHT_TONES;
}

// ViewDir: normalized direction from the camera into the sky (world space).
// SunDirection: the direction the sunlight travels in (_CozySunDirection), so it points down at noon.
// Layers: how many slices (1 to 32). Coverage: how much of the sky is cloudy (0..1).
// Thickness: how far apart the slices are, so how tall the clouds look. Contrast: how sharp the edges are.
// Speed: drift speed. Height: how high the clouds float; higher clouds look smaller overhead and pack
// closer together toward the horizon. Curvature: 0 = flat ceiling, higher = bent around a small planet.
// Frequency: how many clouds fit in the same patch of sky (bigger =
// smaller, busier clouds).
// Opacity: overall strength (0 hides the clouds). SilverLining: glow of the clouds, most of all of their outline, when
// the sun or the moon is behind.
// Color is premultiplied by Alpha: final = sky * (1 - Alpha) + Color.
void CozyClouds_float(float3 ViewDir, float3 SunDirection, float3 SunColor, float3 ZenithColor, float3 HorizonColor,
    float Layers, float Coverage, float Thickness, float Contrast, float Speed, float Height, float Curvature, float Frequency, float Opacity,
    float SilverLining, float Time, out float3 Color, out float Alpha)
{
    Color = 0.0;
    Alpha = 0.0;

    float3 direction = normalize(ViewDir);
    float horizonFade = CozyCloudsHorizonFade(direction.y);
    if (horizonFade <= 0.0 || Opacity <= 0.0)
    {
        return;
    }

    int layerCount = clamp((int)round(Layers), 1, COZY_CLOUDS_MAX_LAYERS);
    float2 wind = CozyCloudsWind(Speed, Time);
    float threshold = 1.0 - saturate(Coverage);
    float2 paint;
    float pixelSharpness;
    CozyCloudsPixelSize(_WorldSpaceCameraPos, direction, Height, Curvature, Frequency, paint, pixelSharpness);
    float edgeWidth = CozyCloudsEdgeWidth(Contrast, pixelSharpness);

    // The Sky Controller sends the direction the sunlight travels in; the clouds need the way to the sun.
    float3 sunDirection = -normalize(SunDirection);
    // The layers' colors are multiplied by a flat light: the sun's color in the day (white at noon, so the colors
    // show exactly as picked) and the sky's color at night.
    float sunAbove = saturate(sunDirection.y * 4.0 + 0.25);
    float3 skyLight = lerp(HorizonColor, ZenithColor, 0.5);
    // With a low sun, the bottom layers take more of the sky's color and the top ones the sun's.
    float highSun = smoothstep(0.1, 0.5, sunDirection.y);
    // 1 while the sun is close to the horizon, or already colored on its way there; 0 at night and under a white sun,
    // which only use the light above.
    float sunSaturation = 1.0 - min(SunColor.r, min(SunColor.g, SunColor.b)) / max(max(SunColor.r, max(SunColor.g, SunColor.b)), 1e-3);
    float lowSun = smoothstep(-0.2, -0.02, sunDirection.y)
        * max(1.0 - smoothstep(0.2, 0.5, sunDirection.y), smoothstep(0.02, 0.35, sunSaturation));
    // Close to the horizon the sunlight is redder than the sun's own color.
    float3 lowSunColor = CozyCloudsTint(lerp(CozyCloudsTint(SunColor, 0.0), CozyCloudsTint(HorizonColor, 0.0), 0.5), 0.12);
    float2 towardSun = normalize(sunDirection.xz + float2(1e-5, 0.0)) * COZY_CLOUDS_SUN_STEP;
    // Bright rim around the clouds when the sun is behind them.
    float3 backLight = lerp(max(SunColor, 0.0), lowSunColor, lowSun) * sunAbove * max(SilverLining, 0.0);
    float cosSun = dot(direction, sunDirection);
    float3 rimLight = backLight * CozyCloudsForwardScatter(cosSun, 0.7) * COZY_CLOUDS_RIM_LIGHT;
    // And the light that shines through the cloud itself, closer around the sun.
    float3 glowLight = backLight * CozyCloudsForwardScatter(cosSun, 0.85) * COZY_CLOUDS_GLOW_LIGHT;
    // The moon does the same at night, weaker.
    float3 moonDirection = -normalize(_CozyMoonDirection.xyz + float3(0.0, -1e-5, 0.0));
    float moonAbove = saturate(moonDirection.y * 4.0 + 0.25) * (1.0 - sunAbove);
    float3 moonBackLight = max(_CozyMoonDiscColor.rgb, 0.0) * saturate(_CozyMoonDiscIntensity) * moonAbove
        * max(SilverLining, 0.0) * COZY_CLOUDS_MOON_LIGHT;
    float cosMoon = dot(direction, moonDirection);
    rimLight += moonBackLight * CozyCloudsForwardScatter(cosMoon, 0.7) * COZY_CLOUDS_RIM_LIGHT;
    glowLight += moonBackLight * CozyCloudsForwardScatter(cosMoon, 0.85) * COZY_CLOUDS_GLOW_LIGHT;

    // How far inside the outline of the whole cloud this spot is: the deepest of all the layers.
    float cloudDepth = 0.0;

    // How much of what is behind the layers so far still shows.
    float transmittance = 1.0;
    // How deep inside the cloud the glow can still be seen, 0 when it is too weak to see at all.
    float rimBrightness = max(rimLight.r, max(rimLight.g, rimLight.b));
    float rimReach = COZY_CLOUDS_RIM_WIDTH * clamp(log(max(rimBrightness, 1e-4) / 0.004), 0.0, 4.0);
    if (max(glowLight.r, max(glowLight.g, glowLight.b)) > 0.01)
    {
        rimReach = max(rimReach, COZY_CLOUDS_GLOW_DEPTH);
    }

    // From the bottom layer, the closest one, to the top: each layer only shows where the ones below leave it open.
    for (int layer = 0; layer < COZY_CLOUDS_MAX_LAYERS; layer++)
    {
        // The glow needs the outline of the whole cloud, so with it the hidden layers count until the spot is known to
        // be deep inside.
        bool hidden = transmittance < 0.01 && cloudDepth >= rimReach;
        if (layer >= layerCount || hidden)
        {
            break;
        }

        float depth;
        float2 uv;
        float cloud = CozyCloudsSlice(_WorldSpaceCameraPos, direction, layer, layerCount, wind, threshold, edgeWidth,
            Thickness, Height, Curvature, Frequency, paint, depth, uv);
        cloudDepth = max(cloudDepth, depth);
        if (cloud <= 0.0 || transmittance < 0.01)
        {
            continue;
        }

        float height01 = layerCount > 1 ? layer / (layerCount - 1.0) : 1.0;
        float3 light = lerp(skyLight, max(SunColor, 0.0), sunAbove * lerp(lerp(0.3, 1.0, height01), 1.0, highSun));
        float3 layerColor = _CozyCloudLayerColors[layer].rgb * light;
        // Each layer finds its own lit side: seen from the ground the layers are shifted from one another.
        float facingSun = 0.0;
        if (lowSun > 0.0)
        {
            facingSun = CozyCloudsFacingSun(uv + wind, towardSun, layer, paint);
        }
        layerColor = lerp(layerColor, CozyCloudsLowSunColor(_CozyCloudLayerColors[layer].rgb, height01, facingSun,
            ZenithColor, HorizonColor, lowSunColor), lowSun);
        Color += transmittance * cloud * layerColor;
        transmittance *= 1.0 - cloud;
    }

    // The glow starts at the outline against the sky and fades into the cloud. Lighting the edge of every layer
    // instead would draw a bright line between all the bands, like the lines of a contour map.
    Alpha = 1.0 - transmittance;
    float rim = exp(-cloudDepth / COZY_CLOUDS_RIM_WIDTH);
    // The light shining through fades with the depth too, but some of it gets through the thickest clouds.
    float thin = saturate(1.0 - cloudDepth / COZY_CLOUDS_GLOW_DEPTH);
    Color += (rimLight * rim + glowLight * lerp(0.35, 1.0, thin * thin)) * Alpha;

    float strength = saturate(Opacity) * horizonFade;
    Color *= strength;
    Alpha *= strength;
}

void CozyClouds_half(half3 ViewDir, half3 SunDirection, half3 SunColor, half3 ZenithColor, half3 HorizonColor,
    half Layers, half Coverage, half Thickness, half Contrast, half Speed, half Height, half Curvature, half Frequency, half Opacity,
    half SilverLining, half Time, out half3 Color, out half Alpha)
{
    float3 color;
    float alpha;
    CozyClouds_float(ViewDir, SunDirection, SunColor, ZenithColor, HorizonColor, Layers, Coverage, Thickness,
        Contrast, Speed, Height, Curvature, Frequency, Opacity, SilverLining, Time, color, alpha);
    Color = (half3)color;
    Alpha = (half)alpha;
}

#endif
