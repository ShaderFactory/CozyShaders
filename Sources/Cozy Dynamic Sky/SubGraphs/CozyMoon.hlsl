#ifndef COZY_MOON_INCLUDED
#define COZY_MOON_INCLUDED

// The moon, set by the Sky Controller. Shared by its sprite (CozySkySprites.hlsl) and the clouds in front of it
// (CozyClouds.hlsl). Globals start at 0: without a Sky Controller there is no moon.

// The direction the moonlight travels in, like _CozySunDirection.
float4 _CozyMoonDirection;
float4 _CozyMoonDiscColor;
float _CozyMoonSize;
float _CozyMoonDiscIntensity;

#endif
