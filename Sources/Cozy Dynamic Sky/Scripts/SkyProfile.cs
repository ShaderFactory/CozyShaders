using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// The look of a sky: colors over the day, sun, moon, ambient light, fog, stars and clouds.
    /// A Sky Controller evaluates it at the current time of day. Make one profile per biome,
    /// season or weather and switch between them with <see cref="SkyController.SetProfile"/>.
    ///
    /// Every gradient runs over one day: left edge = midnight, middle = noon, right edge = midnight.
    /// </summary>
    [CreateAssetMenu(menuName = "Cozy Shaders/Sky Profile", fileName = "New Sky Profile", order = 100)]
    public class SkyProfile : ScriptableObject
    {
        [Header("Sky colors over the day (left: midnight, middle: noon, right: midnight)")]
        [Tooltip("Color straight up.")]
        public Gradient zenithColor = SkyProfileDefaults.CreateZenithGradient();
        [Tooltip("Color at the horizon.")]
        public Gradient horizonColor = SkyProfileDefaults.CreateHorizonGradient();
        [Tooltip("Color below the horizon.")]
        public Gradient groundColor = SkyProfileDefaults.CreateGroundGradient();

        [Header("Sun")]
        [Tooltip("Color of the sun light over the day. Also tints the sun disc in the sky.")]
        public Gradient sunColor = SkyProfileDefaults.CreateSunColorGradient();
        [Tooltip("Sun light intensity when the sun is high. It fades out on its own as the sun sets.")]
        [Min(0f)] public float sunIntensity = SkyProfileDefaults.SunIntensity;
        [Tooltip("Tints the sun sprite, together with the sun color.")]
        public Color sunDiscColor = SkyProfileDefaults.SunDiscColor;
        [Tooltip("Radius of the sun's disc, in radians.")]
        [Range(0f, 0.5f)] public float sunSize = SkyProfileDefaults.SunSize;
        [Tooltip("Brightness of the sun's disc. The short glow painted around it keeps the brightness it has in the sprite.")]
        [Min(0f)] public float sunDiscIntensity = SkyProfileDefaults.SunDiscIntensity;
        // New profiles get the package's CozySun and CozyMoon through the default references in SkyProfile.cs.meta.
        [Tooltip("Image of the sun on a transparent background. The disc is in the middle, 70% of the image wide, with a short glow that ends before the borders. The large glow around it is below. Empty uses the package's sun.")]
        public Texture2D sunSprite;
        [Tooltip("Color of the large soft glow the shader draws around the sun. Multiplied by the sun color.")]
        public Color sunGlowColor = SkyProfileDefaults.SunGlowColor;
        [Tooltip("How far the large glow reaches, in radii of the sun's disc.")]
        [Range(1f, 20f)] public float sunGlowSize = SkyProfileDefaults.SunGlowSize;
        [Tooltip("How strong the large glow is. 0 leaves only the short glow painted in the sprite.")]
        [Range(0f, 2f)] public float sunGlowStrength = SkyProfileDefaults.SunGlowStrength;

        [Header("Moon")]
        [Tooltip("Color of the moon light.")]
        public Color moonColor = SkyProfileDefaults.MoonColor;
        [Tooltip("Moon light intensity when the moon is high.")]
        [Min(0f)] public float moonIntensity = SkyProfileDefaults.MoonIntensity;
        [Tooltip("Tints the moon sprite and the glow it gives the clouds.")]
        public Color moonDiscColor = SkyProfileDefaults.MoonDiscColor;
        [Tooltip("Radius of the moon's disc, in radians.")]
        [Range(0f, 0.5f)] public float moonSize = SkyProfileDefaults.MoonSize;
        [Tooltip("Brightness of the moon's disc. 0 hides the moon and its glow on the clouds. The moon is faint at sunset and sunrise on its own.")]
        [Min(0f)] public float moonDiscIntensity = SkyProfileDefaults.MoonDiscIntensity;
        [Tooltip("Image of the moon, laid out like the sun sprite. Empty uses the package's moon.")]
        public Texture2D moonSprite;
        [Tooltip("Color of the large soft glow the shader draws around the moon.")]
        public Color moonGlowColor = SkyProfileDefaults.MoonGlowColor;
        [Tooltip("How far the large glow reaches, in radii of the moon's disc.")]
        [Range(1f, 20f)] public float moonGlowSize = SkyProfileDefaults.MoonGlowSize;
        [Tooltip("How strong the large glow is. 0 leaves only the short glow painted in the sprite.")]
        [Range(0f, 2f)] public float moonGlowStrength = SkyProfileDefaults.MoonGlowStrength;

        [Header("Ambient light (Trilight) over the day")]
        public Gradient ambientSkyColor = SkyProfileDefaults.CreateAmbientSkyGradient();
        public Gradient ambientEquatorColor = SkyProfileDefaults.CreateAmbientEquatorGradient();
        public Gradient ambientGroundColor = SkyProfileDefaults.CreateAmbientGroundGradient();

        [Header("Fog")]
        public Gradient fogColor = SkyProfileDefaults.CreateFogGradient();
        [Tooltip("How thick the fog is, for Exponential and Exponential Squared fog. 0 is no fog, 1 is a fog density of 0.01.")]
        [FogDensitySlider] public float fogDensity = SkyProfileDefaults.FogDensity;

        [Header("Stars")]
        [Min(0f)] public float starsIntensity = 1f;

        [Header("Clouds")]
        [Range(0f, 1f)] public float cloudDensity = 0.5f;
        [Range(0f, 1f)] public float cloudOpacity = 0f;
        [Min(0f)] public float cloudThickness = 1f;
        [Tooltip("How hard the edges of the clouds and their layers are. 0 is soft, with wide painted strokes; from about 3 up they are cut like paper.")]
        [Min(0f)] public float cloudContrast = 1f;
        [Tooltip("Multiplies how fast the clouds drift.")]
        public float cloudSpeed = 1f;
        [Tooltip("How high the clouds float. Higher clouds look smaller overhead and bunch up toward the horizon.")]
        [Min(0.01f)] public float cloudHeight = 1.5f;
        [Tooltip("0 lays the clouds on a flat ceiling over the world. Higher values bend them down toward the horizon, like a dome.")]
        [Range(0f, 1f)] public float cloudCurvature = 0.05f;
        [Tooltip("How many clouds fit in the same patch of sky. Bigger values make smaller, busier clouds.")]
        [Min(0f)] public float cloudFrequency = 1f;
        [Tooltip("How many stacked layers make up the clouds. Each one shows as its own band of color; more cost more.")]
        [Range(1, 32)] public int cloudLayers = 8;
        [Tooltip("How much the clouds glow when the sun or the moon is behind them, most of all along their outline.")]
        [Min(0f)] public float cloudSilverLining = 1f;
        [Tooltip("Color of the cloud layers: left is the bottom layer (the underside, closest to the ground), right is the top one (the bright tops behind it). At noon the colors show as picked. With a low sun they take the colors of the sky, horizon and ground, and the sun warms only the side turned to it; at night the sky tints them.")]
        public Gradient cloudLayerColors = SkyProfileDefaults.CreateCloudLayerGradient();
        // A new profile gets the package's Handpainted_Grunge_001 through the default reference in SkyProfile.cs.meta.
        [Tooltip("Seamless hand-painted texture, in grays, that cuts the edge of every layer. Strokes lighter than the texture's average push the edge out, darker ones pull it in. Empty keeps plain edges.")]
        public Texture2D cloudPaintTexture;
        [Tooltip("How far the painted strokes move the edges of the layers.")]
        [Range(0f, 1f)] public float cloudPaintStrength = 0.685f;
        [Tooltip("How many times the painted texture repeats. Bigger values make smaller strokes.")]
        [Min(0.01f)] public float cloudPaintScale = 0.19f;

        /// <summary> The look of this profile at <paramref name="timeOfDayHours"/> (0 to 24). </summary>
        public SkyLook Evaluate(float timeOfDayHours)
        {
            // Gradients run from 0 (midnight) to 1 (the next midnight).
            // Exactly 24:00 is the end of the day, so it reads the end of the gradients (the same as 23:59)
            // instead of wrapping to their start, which made the look jump at the end of the slider.
            float dayFraction = timeOfDayHours == SkyController.HoursPerDay
                ? 1f
                : Mathf.Repeat(timeOfDayHours, SkyController.HoursPerDay) / SkyController.HoursPerDay;

            SkyLook look;
            look.zenithColor = EvaluateGradient(zenithColor, dayFraction);
            look.horizonColor = EvaluateGradient(horizonColor, dayFraction);
            look.groundColor = EvaluateGradient(groundColor, dayFraction);

            look.sunColor = EvaluateGradient(sunColor, dayFraction);
            look.sunIntensity = sunIntensity;
            look.sunDiscColor = sunDiscColor;
            look.sunSize = sunSize;
            look.sunDiscIntensity = sunDiscIntensity;
            look.sunSprite = sunSprite;
            look.sunGlowColor = sunGlowColor;
            look.sunGlowSize = sunGlowSize;
            look.sunGlowStrength = sunGlowStrength;

            look.moonColor = moonColor;
            look.moonIntensity = moonIntensity;
            look.moonDiscColor = moonDiscColor;
            look.moonSize = moonSize;
            look.moonDiscIntensity = moonDiscIntensity;
            look.moonSprite = moonSprite;
            look.moonGlowColor = moonGlowColor;
            look.moonGlowSize = moonGlowSize;
            look.moonGlowStrength = moonGlowStrength;

            look.ambientSkyColor = EvaluateGradient(ambientSkyColor, dayFraction);
            look.ambientEquatorColor = EvaluateGradient(ambientEquatorColor, dayFraction);
            look.ambientGroundColor = EvaluateGradient(ambientGroundColor, dayFraction);

            look.fogColor = EvaluateGradient(fogColor, dayFraction);
            look.fogDensity = fogDensity;

            look.starsIntensity = starsIntensity;

            look.cloudDensity = cloudDensity;
            look.cloudOpacity = cloudOpacity;
            look.cloudThickness = cloudThickness;
            look.cloudContrast = cloudContrast;
            look.cloudSpeed = cloudSpeed;
            look.cloudHeight = cloudHeight;
            look.cloudCurvature = cloudCurvature;
            look.cloudFrequency = cloudFrequency;
            look.cloudLayers = cloudLayers;
            look.cloudSilverLining = cloudSilverLining;
            look.cloudLayerColors = cloudLayerColors;
            look.cloudLayerColorsFrom = null;
            look.cloudLayerColorsBlend = 1f;
            look.cloudPaintTexture = cloudPaintTexture;
            look.cloudPaintStrength = cloudPaintTexture != null ? cloudPaintStrength : 0f;
            look.cloudPaintScale = cloudPaintScale;

            return look;
        }

        private static Color EvaluateGradient(Gradient gradient, float dayFraction)
        {
            return gradient != null ? gradient.Evaluate(dayFraction) : Color.black;
        }
    }
}
