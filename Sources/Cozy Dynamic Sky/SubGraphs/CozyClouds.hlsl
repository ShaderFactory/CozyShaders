#ifndef COZY_CLOUDS_INCLUDED
#define COZY_CLOUDS_INCLUDED

// Layered sky clouds for the Cozy Dynamic Sky (used by the Sub_CozyClouds subgraph).
//
// The clouds are a stack of flat slices. Every slice is the view direction projected on a ceiling plane
// (xz / y), sampled with a slightly bigger scale than the slice below it. Seen from the ground that is the
// same as a slightly higher plane, so the slices drift apart as the view turns and the stack reads as
// one thick, soft cloud. The slices are composited front to back, bottom slice first.

// Upper bound for the loop, so the compiler knows how far it can go. Layers above it are clamped.
#define COZY_CLOUDS_MAX_LAYERS 32

float CozyCloudsHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// Smooth value noise in 0..1.
float CozyCloudsValueNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = CozyCloudsHash(cell);
    float b = CozyCloudsHash(cell + float2(1.0, 0.0));
    float c = CozyCloudsHash(cell + float2(0.0, 1.0));
    float d = CozyCloudsHash(cell + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Four octaves of value noise, in 0..1.
float CozyCloudsFbm(float2 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int octave = 0; octave < 4; octave++)
    {
        value += amplitude * CozyCloudsValueNoise(p);
        p = p * 2.03 + 17.1;
        amplitude *= 0.5;
    }
    return value / 0.9375;
}

// How much the detail noise slides over the large shape, as a fraction of the drift. This is what slowly changes
// the clouds' outline while they travel; at 0 they keep the same shape forever.
#define COZY_CLOUDS_MORPH 0.05

// Cloud shape at one slice: a large shape broken up by a finer detail noise, the way the old graph multiplied
// two Simple Noise nodes. Both drift together with the wind. Returns how much cloud is there, 0..1.
float CozyCloudsShape(float2 uv, float2 wind, float threshold, float sharpness)
{
    float shape = CozyCloudsFbm(uv + wind);
    float detail = CozyCloudsFbm((uv + wind * (1.0 + COZY_CLOUDS_MORPH)) * 3.1);
    float density = shape * 0.75 + detail * 0.25;
    return saturate((density - threshold) * sharpness);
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

// How much cloud a ray from Origin (world space) finds in one slice, 0..1. Height01: 0 = bottom slice, 1 = top.
// Uv and SliceThreshold: where the ray crosses the slice, to sample the cloud around it.
float CozyCloudsSlice(float3 Origin, float3 Direction, float Height01, float2 Wind, float Threshold, float Sharpness,
    float Thickness, float Height, float Curvature, float Frequency, out float2 Uv, out float SliceThreshold)
{
    // Each slice is a shell at its own altitude: the top of the stack sits Thickness * 0.5 above Height.
    float altitude = max(Height, 0.01) + Height01 * max(Thickness, 0.0) * 0.5;
    float3 origin = Origin * _CozyCloudWorldScale;
    altitude = max(altitude - origin.y, 0.01);
    float2 crossing = origin.xz + Direction.xz * CozyCloudsLayerDistance(Direction.y, altitude, max(Curvature, 0.0));
    Uv = crossing * Frequency * 0.35;
    // Higher slices keep only the cores. Growing with height squared keeps the sides upright and rounds
    // the top like a dome, where a straight ramp makes pointed, spiky tops.
    SliceThreshold = Threshold + Height01 * Height01 * 0.35;
    return CozyCloudsShape(Uv, Wind, SliceThreshold, Sharpness);
}

float2 CozyCloudsWind(float Speed, float Time)
{
    return float2(1.0, 0.35) * Time * Speed * 0.01;
}

float CozyCloudsSharpness(float Contrast)
{
    return 2.0 + max(Contrast, 0.0) * 6.0;
}

// Each slice is thinner when there are more of them, but not by the full count, so more layers make
// the clouds a bit thicker and fuller instead of only smoother.
float CozyCloudsSliceAlpha(float Cloud, int LayerCount)
{
    return 1.0 - pow(saturate(1.0 - Cloud), 3.0 / sqrt((float)LayerCount));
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
    float sharpness = CozyCloudsSharpness(Contrast);

    float transmittance = 1.0;
    for (int layer = 0; layer < COZY_CLOUDS_MAX_LAYERS; layer++)
    {
        if (layer >= layerCount || transmittance < 0.01)
        {
            break;
        }

        // The sky starts each slice at a random height per pixel; the middle of that range is its average.
        float height = layerCount > 1 ? (layer + 0.5) / layerCount : 0.0;
        float2 uv;
        float sliceThreshold;
        float cloud = CozyCloudsSlice(Origin, Direction, height, wind, threshold, sharpness, Thickness, Height,
            Curvature, Frequency, uv, sliceThreshold);
        transmittance *= 1.0 - CozyCloudsSliceAlpha(cloud, layerCount);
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

// ViewDir: normalized direction from the camera into the sky (world space).
// SunDirection: the direction the sunlight travels in (_CozySunDirection), so it points down at noon.
// Layers: how many slices (1 to 32). Coverage: how much of the sky is cloudy (0..1).
// Thickness: how far apart the slices are, so how tall the clouds look. Contrast: how sharp the edges are.
// Speed: drift speed. Height: how high the clouds float; higher clouds look smaller overhead and pack
// closer together toward the horizon. Curvature: 0 = flat ceiling, higher = bent around a small planet.
// Frequency: how many clouds fit in the same patch of sky (bigger =
// smaller, busier clouds).
// Opacity: overall strength (0 hides the clouds). SilverLining: glow of thin edges when the sun is behind.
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

    // The Sky Controller sends the direction the sunlight travels in; the clouds need the way to the sun.
    float3 sunDirection = -normalize(SunDirection);
    // Sunlight on the clouds fades out as the sun sets, so at night only the sky colors light them.
    float sunAbove = saturate(sunDirection.y * 4.0 + 0.25);
    float3 sunLight = max(SunColor, 0.0) * sunAbove;
    float3 skyLight = lerp(HorizonColor, ZenithColor, 0.5);
    // A short step toward the sun on the ceiling plane, to see whether cloud above shades this spot.
    float2 towardSun = sunDirection.xz / max(abs(sunDirection.y), 0.2) * 0.08;
    float cosToSun = dot(direction, sunDirection);
    float scatter = CozyCloudsForwardScatter(cosToSun, 0.7);
    // 1 looking straight at the sun, falling off quickly away from it.
    float backlit = pow(saturate(cosToSun * 0.5 + 0.5), 6.0);

    float threshold = 1.0 - saturate(Coverage);
    float sharpness = CozyCloudsSharpness(Contrast);

    // A different start between slices for every pixel, so the slices blend into a soft gradient instead of
    // showing as stair steps where the view is shallow.
    float jitter = CozyCloudsHash(direction.xz * 937.1 + direction.y * 211.7);

    float transmittance = 1.0;
    for (int layer = 0; layer < COZY_CLOUDS_MAX_LAYERS; layer++)
    {
        if (layer >= layerCount || transmittance < 0.01)
        {
            break;
        }

        // 0 = bottom slice, 1 = top slice.
        float height = layerCount > 1 ? saturate((layer + jitter) / layerCount) : 0.0;
        float2 uv;
        float sliceThreshold;
        float cloud = CozyCloudsSlice(_WorldSpaceCameraPos, direction, height, wind, threshold, sharpness, Thickness,
            Height, Curvature, Frequency, uv, sliceThreshold);
        if (cloud <= 0.0)
        {
            continue;
        }

        float sliceAlpha = CozyCloudsSliceAlpha(cloud, layerCount);
        float shade = CozyCloudsShape(uv + towardSun, wind, sliceThreshold, sharpness);
        float direct = lerp(1.0, 0.45, shade) * lerp(0.75, 1.0, height);
        // With the sun behind the clouds, their thick cores go darker so the glowing edges stand out.
        direct *= lerp(1.0, 0.5, backlit * cloud);
        // Thin parts (cloud near 0 or the start of an edge) let the most light through.
        float thinness = saturate(1.0 - cloud) * saturate(cloud * 4.0);
        float silver = scatter * thinness * max(SilverLining, 0.0) * 1.5;

        float3 sliceColor = skyLight * lerp(0.8, 1.0, height) + sunLight * (direct + silver);
        Color += transmittance * sliceAlpha * sliceColor;
        Alpha += transmittance * sliceAlpha;
        transmittance *= 1.0 - sliceAlpha;
    }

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
