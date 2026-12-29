#ifndef COZY_SKY_SPRITES_INCLUDED
#define COZY_SKY_SPRITES_INCLUDED

#include "CozyMoon.hlsl"

// The sun and the moon of the Cozy Dynamic Sky: two images with their glow painted in, set in the Sky Profile.

TEXTURE2D(_CozySunSprite);
TEXTURE2D(_CozyMoonSprite);
// Unity reads the filter and wrap mode from the name.
SAMPLER(sampler_CozySprite_Trilinear_Clamp);
// x: 1 when the profile has its own sun sprite, y: the same for the moon.
float4 _CozySkySprites;
// The axis the sun and moon turn around, which is the right side of their sprites all day long.
float4 _CozySkyPathAxis;

// Half the width of the image, in radii of the disc painted in the middle of it.
#define COZY_SPRITE_REACH 4.0

// Where Direction falls on a sprite facing the viewer, 0..1. TowardLight: the way to the sun or moon.
// Size: radius of the disc, in radians.
float2 CozySpriteUv(float3 Direction, float3 TowardLight, float Size)
{
    float3 right = normalize(_CozySkyPathAxis.xyz + float3(1e-5, 0.0, 0.0));
    float3 up = cross(TowardLight, right);
    float2 offset = float2(dot(Direction, right), dot(Direction, up)) / max(dot(Direction, TowardLight), 0.05);
    return offset / (tan(clamp(Size, 1e-4, 0.5)) * COZY_SPRITE_REACH) * 0.5 + 0.5;
}

// Adds one sprite to the sky. The glow is light on top of the sky; the disc covers what is behind it, like the stars.
float3 CozyAddSprite(float3 Sky, float4 Sprite, float2 Uv, float3 Direction, float3 TowardLight, float3 Tint, float Intensity)
{
    // The sprite is on this side of the sky only, inside its image, and sinks behind the horizon.
    float2 border = min(Uv, 1.0 - Uv);
    float visible = step(0.05, dot(Direction, TowardLight)) * step(0.0, min(border.x, border.y));
    visible *= smoothstep(-0.02, 0.02, Direction.y);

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

    Color = CozyAddSprite(Sky, moon, moonUv, direction, towardMoon, _CozyMoonDiscColor.rgb, _CozyMoonDiscIntensity);
    Color = CozyAddSprite(Color, sun, sunUv, direction, towardSun, SunTint, SunIntensity);
}

void CozySkySprites_half(half3 ViewDir, half3 SunDirection, half3 SunTint, half SunSize, half SunIntensity,
    half3 Sky, UnityTexture2D DefaultSun, UnityTexture2D DefaultMoon, out half3 Color)
{
    float3 color;
    CozySkySprites_float(ViewDir, SunDirection, SunTint, SunSize, SunIntensity, Sky, DefaultSun, DefaultMoon, color);
    Color = (half3)color;
}

#endif
