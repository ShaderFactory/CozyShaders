using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Owns the time of day (0 to 24 hours) and everything that follows from it: it turns the sun and
    /// moon lights, sets the global shader values the sky (and any other shader) reads, and updates
    /// ambient light and fog from the current Sky Profile.
    ///
    /// The controller does not own the game clock. Call <see cref="SetTime"/> from your clock, or turn on
    /// Auto Cycle to let the day run by itself while testing.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Cozy Shaders/Sky Controller")]
    public class SkyController : MonoBehaviour
    {
        public const float HoursPerDay = 24f;

        /// <summary> Name of the sky shader the controller drives. Used to check the scene's skybox. </summary>
        public const string SkyShaderName = "Cozy Shaders/Cozy Dynamic Sky";

        [Tooltip("The look of the sky. Switch it at runtime with SetProfile to blend to another look.")]
        [SerializeField] private SkyProfile profile;

        [Tooltip("Time of day in hours: 0 is midnight, 6 sunrise, 12 noon, 18 sunset.")]
        [Range(0f, HoursPerDay)]
        [SerializeField] private float timeOfDay = 9f;

        [Header("Sun path")]
        [Tooltip("Turns the whole sun path around the vertical axis, to choose where the sun rises.")]
        [Range(-180f, 180f)]
        [SerializeField] private float sunPathRotation = 0f;
        [Tooltip("Tilts the sun path so the sun does not pass straight overhead at noon.")]
        [Range(-80f, 80f)]
        [SerializeField] private float sunPathTilt = 25f;

        [Header("Scene")]
        [SerializeField] private Light sunLight;
        [SerializeField] private Light moonLight;
        [Tooltip("Sky material placed in Lighting > Environment. It must use the Cozy Dynamic Sky shader.")]
        [SerializeField] private Material skyMaterial;
        [Tooltip("Set the scene's ambient light (Trilight) from the profile.")]
        [SerializeField] private bool driveAmbientLight = true;
        [Tooltip("Set the scene's fog color and density from the profile.")]
        [SerializeField] private bool driveFog = true;

        /// <summary> Ambient multiplier built into the Cozy shaders, and the default of Ambient Brightness. </summary>
        public const float DefaultAmbientBrightness = 2f;

        [Header("Ambient light")]
        [Tooltip("How bright the sky's ambient light is on every Cozy shader. 2 is the default look, 1 is about as bright as URP Lit, 0 turns the ambient off. Night lights and URP Lit materials do not change.")]
        [Range(0f, 4f)]
        [SerializeField] private float ambientBrightness = DefaultAmbientBrightness;
        [Tooltip("How much of the Sky Profile's ambient color tints the shade by day. 1 uses the profile's colors as they are; lower makes the shade more neutral and brighter, like lowering the S of the color in the color picker; 0 is gray light. At night the profile's colors are always used as they are.")]
        [Range(0f, 1f)]
        [SerializeField] private float ambientSaturation = 0.5f;

        [Header("Baked ambient occlusion")]
        [Tooltip("How dark the baked occlusion is in the Cozy shaders. 0 turns it off, 1 shows it as baked, 2 makes it twice as dark, and so on.")]
        [Range(0f, 4f)]
        [SerializeField] private float ambientOcclusionDarkness = 1f;
        [Tooltip("How far the shading reaches out from corners and contact points. 0 keeps the baked size; below 0 pulls it tight into the corners, above 0 spreads it out.")]
        [Range(-0.95f, 4f)]
        [SerializeField] private float ambientOcclusionSpread = 0f;
        [Tooltip("How much the baked occlusion also darkens direct sunlight. 0 darkens only the sky light (physically correct); 1 keeps corners dark even in full sun, for a painted look.")]
        [Range(0f, 1f)]
        [SerializeField] private float ambientOcclusionOnSunlight = 1f;

        [Header("Night lights")]
        [Tooltip("Color and strength of the lights marked with Cozy Night Light, such as street lamps. They are baked with the ambient occlusion and only shown between the hours below.")]
        [ColorUsage(false, true)]
        [SerializeField] private Color nightLightColor = new Color(1f, 0.72f, 0.4f);
        [Tooltip("Hour the night lights switch on.")]
        [Range(0f, HoursPerDay)]
        [SerializeField] private float nightLightsOnHour = 18.5f;
        [Tooltip("Hour the night lights switch off.")]
        [Range(0f, HoursPerDay)]
        [SerializeField] private float nightLightsOffHour = 5.5f;
        [Tooltip("Hours the lights take to fade in and out. 0 switches them at once.")]
        [Range(0f, 2f)]
        [SerializeField] private float nightLightsFadeHours = 0.25f;
        [Tooltip("How strongly the night lights' light follows the detail of the normal maps (the side of a rock facing a lamp lit, the far side darker). 0 leaves it flat, as baked; 1 is normal; higher exaggerates it. Only at Material Quality High, in shaders that support it (the terrain).")]
        [Range(0f, 4f)]
        [SerializeField] private float nightLightRelief = 1f;

        [Header("Quality")]
        [Tooltip("Material Quality of the Cozy shaders (the Material Quality keyword). High adds the night light relief: the terrain's normal-map detail is shaded toward the lamps. Automatic is High on desktop and consoles and Medium on phones and tablets.")]
        [SerializeField] private CozyMaterialQuality materialQuality = CozyMaterialQuality.Automatic;

        [Header("Auto cycle (Play mode only)")]
        [Tooltip("Advance the time by itself. Leave it off when a game clock calls SetTime.")]
        [SerializeField] private bool autoCycle = false;
        [Tooltip("Real minutes for one full day when Auto Cycle is on.")]
        [Min(0.01f)]
        [SerializeField] private float dayLengthMinutes = 10f;

        [Header("Events")]
        [Tooltip("Night starts when the sun goes this many degrees below the horizon, and ends when it comes back up past it.")]
        [Range(-18f, 10f)]
        [SerializeField] private float nightSunAngle = -4f;
        [Tooltip("The sun rises above the horizon.")]
        [SerializeField] private UnityEvent onSunrise = new UnityEvent();
        [Tooltip("The sun sets below the horizon.")]
        [SerializeField] private UnityEvent onSunset = new UnityEvent();
        [Tooltip("Night starts. Also called when the controller starts at night, so lights can switch on.")]
        [SerializeField] private UnityEvent onNightStart = new UnityEvent();
        [Tooltip("Night ends. Also called when the controller starts in the day, so lights can switch off.")]
        [SerializeField] private UnityEvent onNightEnd = new UnityEvent();

        /// <summary> The sun rises above the horizon. </summary>
        public event Action Sunrise;
        /// <summary> The sun sets below the horizon. </summary>
        public event Action Sunset;
        /// <summary> Night starts (also raised when the controller starts at night). </summary>
        public event Action NightStarted;
        /// <summary> Night ends (also raised when the controller starts in the day). </summary>
        public event Action NightEnded;

        // Profile blending: while blending, the look moves from the previous profile to the current one.
        private SkyProfile blendFromProfile;
        private float blendStartTime;
        private float blendDuration;

        // Last known state, to raise events only when it changes. Null until the first update.
        private bool? sunWasUp;
        private bool? wasNight;

        /// <summary> Time of day in hours, 0 to 24. </summary>
        public float TimeOfDay => timeOfDay;
        public SkyProfile Profile => profile;
        public Light SunLight => sunLight;
        public Light MoonLight => moonLight;
        public Material SkyMaterial => skyMaterial;
        public bool DrivesFog => driveFog;
        public bool IsSunUp => sunWasUp ?? false;
        public bool IsNight => wasNight ?? false;
        /// <summary> The look applied on the last update, after any profile blend. </summary>
        public SkyLook CurrentLook { get; private set; }

        /// <summary>
        /// While true, no Sky Controller changes the ambient light. The ambient occlusion bake sets a plain
        /// white sky and needs it to stay white until the bake is done.
        /// </summary>
        public static bool HoldAmbientLight { get; set; }

        /// <summary> Sets the time of day in hours. Values outside 0 to 24 wrap around. </summary>
        public void SetTime(float hours)
        {
            timeOfDay = WrapHours(hours);
            Apply();
        }

        /// <summary>
        /// Switches to another profile. With a blend time above zero (in Play mode) the sky blends
        /// smoothly to the new look; otherwise it switches at once.
        /// </summary>
        public void SetProfile(SkyProfile newProfile, float blendSeconds = 0f)
        {
            if (newProfile == profile)
            {
                return;
            }

            bool canBlend = Application.isPlaying && blendSeconds > 0f && profile != null && newProfile != null;
            if (canBlend)
            {
                // A blend that is cut short restarts from the profile it was heading to.
                blendFromProfile = profile;
                blendStartTime = Time.time;
                blendDuration = blendSeconds;
            }
            else
            {
                blendFromProfile = null;
            }

            profile = newProfile;
            Apply();
        }

        /// <summary> Wires the controller to its lights and sky material. Used by the Cozy Sky setup. </summary>
        public void Configure(Light sun, Light moon, Material sky, SkyProfile skyProfile)
        {
            sunLight = sun;
            moonLight = moon;
            skyMaterial = sky;
            profile = skyProfile;
            Apply();
        }

        private void OnEnable()
        {
            sunWasUp = null;
            wasNight = null;
            Apply();
        }

        private void OnValidate()
        {
            timeOfDay = WrapHours(timeOfDay);

#if UNITY_EDITOR
            // Lights and render settings should not be changed while Unity validates the object,
            // so apply the new values right after.
            UnityEditor.EditorApplication.delayCall += ApplyIfStillAlive;
#endif
        }

        private void ApplyIfStillAlive()
        {
            if (this != null && isActiveAndEnabled)
            {
                Apply();
            }
        }

        private void Update()
        {
            if (Application.isPlaying && autoCycle)
            {
                float hoursPerSecond = HoursPerDay / (dayLengthMinutes * 60f);
                timeOfDay = WrapHours(timeOfDay + Time.deltaTime * hoursPerSecond);
            }

            // Runs in Edit Mode too (ExecuteAlways), so the scene follows the time slider.
            Apply();
        }

        /// <summary> Applies the current time and profile to the lights, render settings and shaders. </summary>
        public void Apply()
        {
            // The sun turns around the scene once a day: 6:00 on the horizon, 12:00 at its highest.
            float sunAngle = timeOfDay / HoursPerDay * 360f - 90f;
            Quaternion path = Quaternion.Euler(0f, sunPathRotation, 0f) * Quaternion.AngleAxis(sunPathTilt, Vector3.forward);
            Quaternion sunRotation = path * Quaternion.Euler(sunAngle, 0f, 0f);
            Quaternion moonRotation = path * Quaternion.Euler(sunAngle + 180f, 0f, 0f);

            // Directions the lights shine in. A light shining downwards is above the horizon.
            Vector3 sunDirection = sunRotation * Vector3.forward;
            Vector3 moonDirection = moonRotation * Vector3.forward;
            float sunHeight = -sunDirection.y;
            float moonHeight = -moonDirection.y;
            float daylight = HorizonFade(sunHeight);
            float moonlight = HorizonFade(moonHeight);

            SkyLook look = EvaluateLook();
            CurrentLook = look;

            UpdateLight(sunLight, sunRotation, look.sunColor, look.sunIntensity * daylight);
            UpdateLight(moonLight, moonRotation, look.moonColor, look.moonIntensity * moonlight);

            // URP renders the shadows of RenderSettings.sun, so hand that role to whichever light is up.
            Light mainLight = daylight > 0f || moonLight == null ? sunLight : moonLight;
            if (mainLight != null)
            {
                RenderSettings.sun = mainLight;
            }

            if (driveAmbientLight && !HoldAmbientLight)
            {
                // A saturated blue ambient has almost no red, so grass and earth in the shade went dark and teal.
                // Only by day: the blue of the night is wanted.
                float saturation = Mathf.Lerp(1f, ambientSaturation, daylight);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = ScaleSaturation(look.ambientSkyColor, saturation);
                RenderSettings.ambientEquatorColor = ScaleSaturation(look.ambientEquatorColor, saturation);
                RenderSettings.ambientGroundColor = ScaleSaturation(look.ambientGroundColor, saturation);
            }

            if (driveFog)
            {
                RenderSettings.fogColor = look.fogColor;
                RenderSettings.fogDensity = look.fogDensity;
            }

            SetShaderGlobals(look, sunDirection, moonDirection, daylight);
            SetSkySpriteGlobals(look, path * Vector3.left, MoonVisibility(sunHeight));
            SetSkyGradientShapeGlobals();
            Shader.SetGlobalFloat(SkyShaderProperties.TimeOfDay, timeOfDay);
            // The shader adds 1 back, so that a scene without a Sky Controller (global left at 0) shows the
            // occlusion as baked instead of none.
            Shader.SetGlobalFloat(SkyShaderProperties.AmbientOcclusionDarkness, ambientOcclusionDarkness - 1f);
            // The shaders already multiply by the default, so only the difference to it is sent. A scene without a
            // Sky Controller (global at 0) gets the default.
            Shader.SetGlobalFloat(SkyShaderProperties.AmbientBrightness, ambientBrightness / DefaultAmbientBrightness - 1f);
            Shader.SetGlobalFloat(SkyShaderProperties.AmbientOcclusionSpread, ambientOcclusionSpread);
            Shader.SetGlobalFloat(SkyShaderProperties.AmbientOcclusionOnSunlight, ambientOcclusionOnSunlight);
            Color nightLights = nightLightColor * NightLightsAmount();
            Shader.SetGlobalColor(SkyShaderProperties.NightLights, nightLights);
            // Objects without a lightmap read the night lights from the light probes, which only hold them after
            // the Cozy bake. Without baked probes, Unity's probes are the plain ambient: their green is not lamp light.
            Shader.SetGlobalColor(SkyShaderProperties.ProbeNightLights, HasBakedLightProbes() ? nightLights : Color.black);
            Shader.SetGlobalFloat(SkyShaderProperties.NightLightRelief, nightLightRelief);
            CozyNightLight.SendToShaders(ViewerPosition());
            ApplyMaterialQuality();
            UpdateEvents(sunHeight);
        }

        // The Material Quality keyword is global: one of these is on for every Cozy shader that has it.
        private static readonly string[] MaterialQualityKeywords =
        {
            "MATERIAL_QUALITY_HIGH", "MATERIAL_QUALITY_MEDIUM", "MATERIAL_QUALITY_LOW",
        };

        /// <summary> The Material Quality in use: Automatic resolved for the platform the game runs on. </summary>
        public CozyMaterialQuality EffectiveMaterialQuality
        {
            get
            {
                if (materialQuality != CozyMaterialQuality.Automatic)
                {
                    return materialQuality;
                }

                return Application.isMobilePlatform ? CozyMaterialQuality.Medium : CozyMaterialQuality.High;
            }
        }

        private void ApplyMaterialQuality()
        {
            CozyMaterialQuality quality = EffectiveMaterialQuality;
            string wanted = quality == CozyMaterialQuality.Low ? MaterialQualityKeywords[2]
                : quality == CozyMaterialQuality.Medium ? MaterialQualityKeywords[1]
                : MaterialQualityKeywords[0];
            if (Shader.IsKeywordEnabled(wanted))
            {
                return;
            }

            foreach (string keyword in MaterialQualityKeywords)
            {
                Shader.DisableKeyword(keyword);
            }
            Shader.EnableKeyword(wanted);
        }

        // Where the scene is seen from, to pick the closest lamps when there are more than the shaders take.
        private static Vector3 ViewerPosition()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null
                && UnityEditor.SceneView.lastActiveSceneView.camera != null)
            {
                return UnityEditor.SceneView.lastActiveSceneView.camera.transform.position;
            }
#endif
            Camera mainCamera = Camera.main;
            return mainCamera != null ? mainCamera.transform.position : Vector3.zero;
        }

        private SkyLook EvaluateLook()
        {
            if (profile == null)
            {
                return default;
            }

            SkyLook look = profile.Evaluate(timeOfDay);

            if (blendFromProfile != null)
            {
                float progress = blendDuration > 0f ? (Time.time - blendStartTime) / blendDuration : 1f;
                if (progress >= 1f || !Application.isPlaying)
                {
                    blendFromProfile = null;
                }
                else
                {
                    look = SkyLook.Lerp(blendFromProfile.Evaluate(timeOfDay), look, Mathf.SmoothStep(0f, 1f, progress));
                }
            }

            return look;
        }

        private static void UpdateLight(Light light, Quaternion rotation, Color color, float intensity)
        {
            if (light == null)
            {
                return;
            }

            light.transform.rotation = rotation;
            light.color = color;
            light.intensity = intensity;

            // A light below the horizon is turned off so it does not cost a shadow pass.
            bool shouldBeOn = intensity > 0f;
            if (light.enabled != shouldBeOn)
            {
                light.enabled = shouldBeOn;
            }
        }

        /// <summary> Scales the saturation and keeps the hue and value, so a less saturated color is also a brighter one. </summary>
        private static Color ScaleSaturation(Color color, float scale)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            Color result = Color.HSVToRGB(hue, saturation * scale, value, true);
            result.a = color.a;
            return result;
        }

        private static void SetShaderGlobals(SkyLook look, Vector3 sunDirection, Vector3 moonDirection, float daylight)
        {
            // SetGlobalColor converts colors to linear space when the project uses Linear color space.
            Shader.SetGlobalVector(SkyShaderProperties.SunDirection, sunDirection);
            Shader.SetGlobalVector(SkyShaderProperties.MoonDirection, moonDirection);
            Shader.SetGlobalColor(SkyShaderProperties.ZenithColor, look.zenithColor);
            Shader.SetGlobalColor(SkyShaderProperties.HorizonColor, look.horizonColor);
            Shader.SetGlobalColor(SkyShaderProperties.GroundColor, look.groundColor);
            Shader.SetGlobalColor(SkyShaderProperties.SunDiscColor, look.sunDiscColor * look.sunColor);
            Shader.SetGlobalFloat(SkyShaderProperties.SunSize, look.sunSize);
            Shader.SetGlobalFloat(SkyShaderProperties.SunDiscIntensity, look.sunDiscIntensity);
            Shader.SetGlobalFloat(SkyShaderProperties.StarsIntensity, look.starsIntensity);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudDensity, look.cloudDensity);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudOpacity, look.cloudOpacity);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudThickness, look.cloudThickness);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudContrast, look.cloudContrast);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudSpeed, look.cloudSpeed);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudHeight, look.cloudHeight);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudCurvature, look.cloudCurvature);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudFrequency, look.cloudFrequency);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudLayers, look.cloudLayers);
            Shader.SetGlobalFloat(SkyShaderProperties.CloudSilverLining, look.cloudSilverLining);
            SetCloudPaintGlobals(look);

            Shader.SetGlobalFloat(SkyShaderProperties.Daylight, daylight);
            Shader.SetGlobalColor(SkyShaderProperties.SunColor, look.sunColor);
            Shader.SetGlobalColor(SkyShaderProperties.FogColor, look.fogColor);
        }

        /// <summary> The images of the sun and moon. The sky shader has the package's own, for a profile without them. </summary>
        private static void SetSkySpriteGlobals(SkyLook look, Vector3 pathAxis, float moonVisibility)
        {
            Shader.SetGlobalVector(SkyShaderProperties.SkyPathAxis, pathAxis);
            Shader.SetGlobalColor(SkyShaderProperties.MoonDiscColor, look.moonDiscColor);
            Shader.SetGlobalFloat(SkyShaderProperties.MoonSize, look.moonSize);
            Shader.SetGlobalFloat(SkyShaderProperties.MoonDiscIntensity, look.moonDiscIntensity * moonVisibility);
            Shader.SetGlobalTexture(SkyShaderProperties.SunSprite, look.sunSprite != null ? look.sunSprite : Texture2D.blackTexture);
            Shader.SetGlobalTexture(SkyShaderProperties.MoonSprite, look.moonSprite != null ? look.moonSprite : Texture2D.blackTexture);
            Shader.SetGlobalVector(SkyShaderProperties.SkySprites,
                new Vector4(look.sunSprite != null ? 1f : 0f, look.moonSprite != null ? 1f : 0f, 0f, 0f));
            Shader.SetGlobalVector(SkyShaderProperties.SunGlow,
                PackGlow(look.sunGlowColor * look.sunColor, look.sunGlowStrength, look.sunGlowSize));
            Shader.SetGlobalVector(SkyShaderProperties.MoonGlow,
                PackGlow(look.moonGlowColor, look.moonGlowStrength, look.moonGlowSize));
        }

        /// <summary>
        /// How much of the moon shows: faint and see-through while the sun is at the horizon, all of it once the sky is
        /// dark. Below an intensity of 1 the sky shows through the moon, and its glow and its light on the clouds fade too.
        /// </summary>
        private static float MoonVisibility(float sunHeight)
        {
            const float twilightVisibility = 0.12f;
            // Sun heights as the sine of its angle: about 3 and 30 degrees below the horizon.
            const float fadeStart = -0.05f;
            const float fadeEnd = -0.5f;
            float darkness = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, fadeEnd, sunHeight));
            // Squared, so the moon stays faint through the colors of the sunset and takes over after them.
            return Mathf.Lerp(twilightVisibility, 1f, darkness * darkness);
        }

        private static Vector4 PackGlow(Color color, float strength, float size)
        {
            // Unlike SetGlobalColor, vectors are sent as they are, so convert the color here.
            Color light = (QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color) * strength;
            return new Vector4(light.r, light.g, light.b, size);
        }

        private static readonly Vector4[] cloudLayerColors = new Vector4[SkyShaderProperties.MaxCloudLayers];

        /// <summary> The color of every cloud layer and the hand-painted texture that cuts their edges. </summary>
        private static void SetCloudPaintGlobals(SkyLook look)
        {
            // The same count the shader gets when it rounds the layers.
            int layerCount = Mathf.Clamp(Mathf.FloorToInt(look.cloudLayers + 0.5f), 1, cloudLayerColors.Length);
            for (int layer = 0; layer < cloudLayerColors.Length; layer++)
            {
                float height = layerCount > 1 ? Mathf.Clamp01(layer / (layerCount - 1f)) : 0f;
                Color color = look.EvaluateCloudLayerColor(height);
                // Unlike SetGlobalColor, arrays are sent as they are, so convert the colors here.
                cloudLayerColors[layer] = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
            }
            Shader.SetGlobalVectorArray(SkyShaderProperties.CloudLayerColors, cloudLayerColors);
            Shader.SetGlobalColor(SkyShaderProperties.CloudGroundLight, look.ambientGroundColor);

            Shader.SetGlobalTexture(SkyShaderProperties.CloudNoiseTexture, CloudNoise.Texture);

            Texture2D paint = look.cloudPaintTexture;
            bool isSrgb = paint != null && paint.isDataSRGB && QualitySettings.activeColorSpace == ColorSpace.Linear;
            Shader.SetGlobalTexture(SkyShaderProperties.CloudPaintTexture, paint != null ? paint : Texture2D.grayTexture);
            Shader.SetGlobalVector(SkyShaderProperties.CloudPaint,
                new Vector4(paint != null ? look.cloudPaintStrength : 0f, look.cloudPaintScale, isSrgb ? 1f : 0f,
                    paint != null && paint.mipmapCount > 1 ? 1f : 0f));
        }

        // Names of the gradient settings on the Cozy Dynamic Sky material.
        private static readonly int SkyMaterialZenithBlend = Shader.PropertyToID("_ZenithBlend");
        private static readonly int SkyMaterialHorizonBlend = Shader.PropertyToID("_HorizonBlend");
        private static readonly int SkyMaterialNadirBlend = Shader.PropertyToID("_NadirBlend");
        private static readonly int SkyMaterialExposure = Shader.PropertyToID("_ExposureMultiplier");

        /// <summary>
        /// The gradient's shape lives on the sky material, not in the profile. Copy it to globals so
        /// shaders that reflect the sky (Cozy Water) draw the same gradient as the sky itself.
        /// </summary>
        private void SetSkyGradientShapeGlobals()
        {
            Shader.SetGlobalFloat(SkyShaderProperties.SkyZenithBlend, ReadSkyMaterialFloat(SkyMaterialZenithBlend, 1f));
            Shader.SetGlobalFloat(SkyShaderProperties.SkyHorizonBlend, ReadSkyMaterialFloat(SkyMaterialHorizonBlend, 6f));
            Shader.SetGlobalFloat(SkyShaderProperties.SkyNadirBlend, ReadSkyMaterialFloat(SkyMaterialNadirBlend, 1f));
            Shader.SetGlobalFloat(SkyShaderProperties.SkyExposure, ReadSkyMaterialFloat(SkyMaterialExposure, 1f));
        }

        private float ReadSkyMaterialFloat(int propertyId, float defaultValue)
        {
            if (skyMaterial == null || !skyMaterial.HasProperty(propertyId))
            {
                return defaultValue;
            }

            return skyMaterial.GetFloat(propertyId);
        }

        private void UpdateEvents(float sunHeight)
        {
            bool sunUp = sunHeight > 0f;
            bool night = sunHeight < Mathf.Sin(nightSunAngle * Mathf.Deg2Rad);

            if (sunWasUp.HasValue && sunUp != sunWasUp.Value)
            {
                if (sunUp)
                {
                    onSunrise.Invoke();
                    Sunrise?.Invoke();
                }
                else
                {
                    onSunset.Invoke();
                    Sunset?.Invoke();
                }
            }

            // Night events also fire on the first update, so listeners start in the right state.
            if (!wasNight.HasValue || night != wasNight.Value)
            {
                if (night)
                {
                    onNightStart.Invoke();
                    NightStarted?.Invoke();
                }
                else
                {
                    onNightEnd.Invoke();
                    NightEnded?.Invoke();
                }
            }

            sunWasUp = sunUp;
            wasNight = night;
        }

        /// <summary> 0 below the horizon, rising smoothly to 1 once the light is about 12 degrees up. </summary>
        private static float HorizonFade(float height)
        {
            const float fadeStart = -0.02f;
            const float fadeEnd = 0.2f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, fadeEnd, height));
        }

        /// <summary> True when the scene's lighting data holds baked light probes (the Cozy bake fills them). </summary>
        private static bool HasBakedLightProbes()
        {
            LightProbes probes = LightmapSettings.lightProbes;
            return probes != null && probes.count > 0;
        }

        /// <summary> 0 to 1: how far the night lights are switched on at the current time. </summary>
        public float NightLightsAmount()
        {
            // Hours since the lights switched on, and how long they stay on; both wrap past midnight.
            float sinceOn = Mathf.Repeat(timeOfDay - nightLightsOnHour, HoursPerDay);
            float onFor = Mathf.Repeat(nightLightsOffHour - nightLightsOnHour, HoursPerDay);
            if (sinceOn > onFor)
            {
                return 0f;
            }
            if (nightLightsFadeHours <= 0f)
            {
                return 1f;
            }
            float fadeIn = Mathf.Clamp01(sinceOn / nightLightsFadeHours);
            float fadeOut = Mathf.Clamp01((onFor - sinceOn) / nightLightsFadeHours);
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(fadeIn, fadeOut));
        }

        private static float WrapHours(float hours)
        {
            // Keep exactly 24 as 24 so the slider can reach its end; everything else wraps into 0..24.
            if (hours == HoursPerDay)
            {
                return hours;
            }
            return Mathf.Repeat(hours, HoursPerDay);
        }
    }
}
