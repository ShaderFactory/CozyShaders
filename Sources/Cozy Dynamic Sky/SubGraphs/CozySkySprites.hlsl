#ifndef COZY_SKY_SPRITES_INCLUDED
#define COZY_SKY_SPRITES_INCLUDED

#include "CozyMoon.hlsl"

// The sun and the moon of the Cozy Dynamic Sky: two images from the Sky
// Profile with a short glow painted in, and a large glow around each one drawn here, so the image is left for the disc.

TEXTURE2D(_CozySunSprite);
TEXTURE2D(_CozyMoonSprite);
// Unity reads the filter and wrap mode from the name.
SAMPLER(sampler_CozySprite_Trilinear_Clamp);
// x: 1 when the profile has its own sun sprite, y: the same for the moon.
float4 _CozySkySprites;
// The axis the sun and moon turn around, which is the right side of their sprites all day long.
float4 _CozySkyPathAxis;

// The large glows. rgb: color times strength, w: how far they reach, in radii of the disc.
float4 _CozySunGlow;
float4 _CozyMoonGlow;

// Half the width of the image, in radii of the disc painted in the middle of it: the disc is 70% of the image.
#define COZY_SPRITE_REACH (1.0 / 0.7)

// Where Direction falls on a sprite facing the viewer, 0..1. TowardLight: the way to the sun or moon.
// Size: radius of the disc, in radians.
float2 CozySpriteUv(float3 Direction, float3 TowardLight, float Size)
{
    float3 right = normalize(_CozySkyPathAxis.xyz + float3(1e-5, 0.0, 0.0));
    float3 up = cross(TowardLight, right);
    float2 offset = float2(dot(Direction, right), dot(Direction, up)) / max(dot(Direction, TowardLight), 0.05);
    return offset / (tan(clamp(Size, 1e-4, 0.5)) * COZY_SPRITE_REACH) * 0.5 + 0.5;
}

// The large glow, 0..1: strongest behind the disc and gone, without an edge, at Size radii of it.
float CozySpriteGlow(float2 Uv, float Size)
{
    float radii = length(Uv - 0.5) * 2.0 * COZY_SPRITE_REACH;
    float fade = saturate(1.0 - (radii - 1.0) / max(Size - 1.0, 1e-3));
    // Dividing by the distance too gives it a bright heart and a long, faint tail.
    return fade * fade * fade / max(radii, 1.0);
}

// Adds one sprite and its large glow to the sky. The glow is light on top of the sky; the disc covers what is behind it, like the stars.
float3 CozyAddSprite(float3 Sky, float4 Sprite, float2 Uv, float3 Direction, float3 TowardLight, float3 Tint,
    float Intensity, float4 Glow)
{
    // The sprite is on this side of the sky only, inside its image, and sinks behind the horizon.
    float2 border = min(Uv, 1.0 - Uv);
    float above = step(0.05, dot(Direction, TowardLight)) * smoothstep(-0.02, 0.02, Direction.y);
    float visible = above * step(0.0, min(border.x, border.y));
    Sky += Glow.rgb * CozySpriteGlow(Uv, Glow.w) * above * saturate(Intensity);

    // Paint programs blend in gamma space and this is linear: the square gives the glow the falloff that was painted.
    float alpha = Sprite.a * Sprite.a * visible;
    float disc = smoothstep(0.4, 1.0, alpha);
    float cover = alpha * smoothstep(0.2, 0.9, alpha) * saturate(Intensity);
    // Only the disc gets the intensity. On the glow it would burn the soft edge into a bigger, hard disc.
    float brightness = lerp(min(Intensity, 1.0), Intensity, disc);
    // Something this bright looks close to white, whatever its color: the tint stays strong on the rim and the glow.
    Tint = lerp(Tint, max(Tint.r, max(Tint.g, Tint.b)), 0.45 * disc);
    return Sky * (1.0 - cover) + Sprite.rgb * Tint * alpha * brightness;
}

// ViewDir: normalized direction from the camera into the sky (world space).
// SunDirection: the direction the sunlight travels in. SunSize: radius of the disc, in radians.
// DefaultSun, DefaultMoon: the package's sprites, for profiles without their own.
void CozySkySprites_float(float3 ViewDir, float3 SunDirection, float3 SunTint, float SunSize, float SunIntensity,
    float3 Sky, UnityTexture2D DefaultSun, UnityTexture2D DefaultMoon, out float3 Color)
{
    float3 direction = normalize(ViewDir);
    float3 towardSun = -normalize(SunDirection + float3(0.0, -1e-5, 0.0));
    float3 towardMoon = -normalize(_CozyMoonDirection.xyz + float3(0.0, -1e-5, 0.0));
    float2 sunUv = CozySpriteUv(direction, towardSun, SunSize);
    float2 moonUv = CozySpriteUv(direction, towardMoon, _CozyMoonSize);

    float4 sun = _CozySkySprites.x > 0.5
        ? SAMPLE_TEXTURE2D(_CozySunSprite, sampler_CozySprite_Trilinear_Clamp, sunUv)
        : SAMPLE_TEXTURE2D(DefaultSun.tex, sampler_CozySprite_Trilinear_Clamp, sunUv);
    float4 moon = _CozySkySprites.y > 0.5
        ? SAMPLE_TEXTURE2D(_CozyMoonSprite, sampler_CozySprite_Trilinear_Clamp, moonUv)
        : SAMPLE_TEXTURE2D(DefaultMoon.tex, sampler_CozySprite_Trilinear_Clamp, moonUv);

    Color = CozyAddSprite(Sky, moon, moonUv, direction, towardMoon, _CozyMoonDiscColor.rgb, _CozyMoonDiscIntensity,
        _CozyMoonGlow);
    Color = CozyAddSprite(Color, sun, sunUv, direction, towardSun, SunTint, SunIntensity, _CozySunGlow);
}

void CozySkySprites_half(half3 ViewDir, half3 SunDirection, half3 SunTint, half SunSize, half SunIntensity,
    half3 Sky, UnityTexture2D DefaultSun, UnityTexture2D DefaultMoon, out half3 Color)
{
    float3 color;
    CozySkySprites_float(ViewDir, SunDirection, SunTint, SunSize, SunIntensity, Sky, DefaultSun, DefaultMoon, color);
    Color = (half3)color;
}

#endif
