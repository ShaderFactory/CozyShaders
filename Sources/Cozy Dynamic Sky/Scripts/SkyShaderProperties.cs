using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Global shader values the Sky Controller sets once per frame with Shader.SetGlobal*.
    /// The Cozy Dynamic Sky shader reads them, and any other shader (water, terrain, foliage)
    /// can declare the same names as global properties to stay in sync with the sky.
    /// </summary>
    public static class SkyShaderProperties
    {
        // Read by the Cozy Dynamic Sky shader.
        public static readonly int SunDirection = Shader.PropertyToID("_CozySunDirection");
        public static readonly int ZenithColor = Shader.PropertyToID("_CozyZenithColor");
        public static readonly int HorizonColor = Shader.PropertyToID("_CozyHorizonColor");
        public static readonly int GroundColor = Shader.PropertyToID("_CozyGroundColor");
        public static readonly int SunDiscColor = Shader.PropertyToID("_CozySunDiscColor");
        public static readonly int SunSize = Shader.PropertyToID("_CozySunSize");
        public static readonly int SunDiscIntensity = Shader.PropertyToID("_CozySunDiscIntensity");
        public static readonly int SunSprite = Shader.PropertyToID("_CozySunSprite");
        public static readonly int MoonDirection = Shader.PropertyToID("_CozyMoonDirection");
        public static readonly int MoonDiscColor = Shader.PropertyToID("_CozyMoonDiscColor");
        public static readonly int MoonSize = Shader.PropertyToID("_CozyMoonSize");
        public static readonly int MoonDiscIntensity = Shader.PropertyToID("_CozyMoonDiscIntensity");
        public static readonly int MoonSprite = Shader.PropertyToID("_CozyMoonSprite");
        /// <summary> x: 1 when the profile has its own sun sprite, y: the same for the moon. 0 uses the package's. </summary>
        public static readonly int SkySprites = Shader.PropertyToID("_CozySkySprites");
        /// <summary> The large glow around the sun. rgb: its color times its strength, w: its size in radii of the disc. </summary>
        public static readonly int SunGlow = Shader.PropertyToID("_CozySunGlow");
        /// <summary> The same for the moon. </summary>
        public static readonly int MoonGlow = Shader.PropertyToID("_CozyMoonGlow");
        /// <summary> The axis the sun and moon turn around, toward the right side of their sprites as they rise. </summary>
        public static readonly int SkyPathAxis = Shader.PropertyToID("_CozySkyPathAxis");
        public static readonly int StarsIntensity = Shader.PropertyToID("_CozyStarsIntensity");
        public static readonly int CloudDensity = Shader.PropertyToID("_CozyCloudDensity");
        public static readonly int CloudOpacity = Shader.PropertyToID("_CozyCloudOpacity");
        public static readonly int CloudThickness = Shader.PropertyToID("_CozyCloudThickness");
        public static readonly int CloudContrast = Shader.PropertyToID("_CozyCloudContrast");
        public static readonly int CloudSpeed = Shader.PropertyToID("_CozyCloudSpeed");
        public static readonly int CloudHeight = Shader.PropertyToID("_CozyCloudHeight");
        public static readonly int CloudCurvature = Shader.PropertyToID("_CozyCloudCurvature");
        public static readonly int CloudFrequency = Shader.PropertyToID("_CozyCloudFrequency");
        public static readonly int CloudLayers = Shader.PropertyToID("_CozyCloudLayers");
        public static readonly int CloudSilverLining = Shader.PropertyToID("_CozyCloudSilverLining");
        /// <summary> Color of each cloud layer, bottom first (<see cref="MaxCloudLayers"/> entries). </summary>
        public static readonly int CloudLayerColors = Shader.PropertyToID("_CozyCloudLayerColors");
        /// <summary> The light the ground sends back up to the clouds. </summary>
        public static readonly int CloudGroundLight = Shader.PropertyToID("_CozyCloudGroundLight");
        public static readonly int CloudNoiseTexture = Shader.PropertyToID("_CozyCloudNoiseTexture");
        public static readonly int CloudPaintTexture = Shader.PropertyToID("_CozyCloudPaintTexture");
        /// <summary> x: strength of the painted edges, y: repeats of the texture, z: 1 when it is an sRGB texture, w: 1 when it has mipmaps. </summary>
        public static readonly int CloudPaint = Shader.PropertyToID("_CozyCloudPaint");
        /// <summary> Most layers the clouds can have. The same as COZY_CLOUDS_MAX_LAYERS in CozyClouds.hlsl. </summary>
        public const int MaxCloudLayers = 32;

        // Not used by the sky itself; set for other shaders that want to follow the time of day.
        /// <summary> Time of day in hours, 0 to 24. </summary>
        public static readonly int TimeOfDay = Shader.PropertyToID("_CozyTimeOfDay");
        /// <summary> 0 when the sun is below the horizon, 1 when it is well above it. </summary>
        public static readonly int Daylight = Shader.PropertyToID("_CozyDaylight");
        public static readonly int SunColor = Shader.PropertyToID("_CozySunColor");
        public static readonly int FogColor = Shader.PropertyToID("_CozyFogColor");

        // Shape of the sky gradient, copied from the sky material so reflections (Cozy Water) match the sky.
        /// <summary> The sky material's Zenith Blend: exponent of the fade towards the zenith color. </summary>
        public static readonly int SkyZenithBlend = Shader.PropertyToID("_CozySkyZenithBlend");
        /// <summary> The sky material's Horizon Blend: exponent of the horizon band, higher is thinner. </summary>
        public static readonly int SkyHorizonBlend = Shader.PropertyToID("_CozySkyHorizonBlend");
        /// <summary> The sky material's Nadir Blend: exponent of the fade towards the ground color. </summary>
        public static readonly int SkyNadirBlend = Shader.PropertyToID("_CozySkyNadirBlend");
        /// <summary> The sky material's Exposure Multiplier. </summary>
        public static readonly int SkyExposure = Shader.PropertyToID("_CozySkyExposure");

        // Read by the Cozy surface shaders (CozyLitBehaviour, through CozyAmbientOcclusion.hlsl).
        /// <summary> Ambient Brightness relative to its default: 0 is the default, 1 twice as bright, -1 no ambient. </summary>
        public static readonly int AmbientBrightness = Shader.PropertyToID("_CozyAmbientBrightness");
        /// <summary> How much darker shaded spots get: their distance below 1 is scaled by 1 + this value. </summary>
        public static readonly int AmbientOcclusionDarkness = Shader.PropertyToID("_CozyAmbientOcclusionDarkness");
        /// <summary> How far shading reaches out from corners: the occlusion is raised to the power 1 + this value. </summary>
        public static readonly int AmbientOcclusionSpread = Shader.PropertyToID("_CozyAmbientOcclusionSpread");
        /// <summary> Color of the baked night lights (the lightmap's green channel), already faded by the hour. Black turns them off. </summary>
        public static readonly int NightLights = Shader.PropertyToID("_CozyNightLights");
        /// <summary> The night light color for objects lit by the light probes (green channel), black while the scene has no baked probes. </summary>
        public static readonly int ProbeNightLights = Shader.PropertyToID("_CozyProbeNightLights");
        /// <summary> Up to 16 Cozy Night Lights: xyz world position, w range. For the night light relief. </summary>
        public static readonly int NightLightPositions = Shader.PropertyToID("_CozyNightLightPositions");
        /// <summary> How many entries of the night light positions are in use. </summary>
        public static readonly int NightLightCount = Shader.PropertyToID("_CozyNightLightCount");
        /// <summary> Strength of the night light relief: 0 flat, 1 normal, higher exaggerates it. </summary>
        public static readonly int NightLightRelief = Shader.PropertyToID("_CozyNightLightRelief");
        /// <summary> 0 to 1: how much of the occlusion also darkens direct sunlight. </summary>
        public static readonly int AmbientOcclusionOnSunlight = Shader.PropertyToID("_CozyAmbientOcclusionOnSunlight");
    }
}
