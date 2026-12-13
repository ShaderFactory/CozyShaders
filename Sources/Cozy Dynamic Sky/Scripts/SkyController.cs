using System;
using System.Collections.Generic;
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

        [Header("Baked lighting (Adaptive Probe Volumes)")]
        [Tooltip("Blend the baked Lighting Scenarios below by time of day. Only does something when the active " +
                 "URP asset uses Adaptive Probe Volumes and the scenarios are baked; otherwise the profile's " +
                 "ambient light is used, as before.")]
        [SerializeField] private bool blendBakedLighting = true;
        [Tooltip("One Lighting Scenario per time of day. The controller blends between the two around the current time.")]
        [SerializeField] private List<BakedLightingTime> bakedLightingTimes = BakedLightingTime.CreateDefaults();
        [Tooltip("Seconds between baked lighting blend updates in Play mode. Blending is cheap but not free, " +
                 "and the light changes slowly, so it does not need to update every frame.")]
        [Min(0f)]
        [SerializeField] private float bakedLightingUpdateInterval = 0.5f;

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

        // Next unscaled time the baked lighting blend may update in Play mode.
        private float nextBakedLightingUpdate;
        // Scenarios last reported as missing, so the warning is not repeated every update.
        private string lastBakedLightingWarning;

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
        /// <summary> The Lighting Scenarios to bake and blend, one per time of day. </summary>
        public IReadOnlyList<BakedLightingTime> BakedLightingTimes => bakedLightingTimes;
        public bool BlendsBakedLighting => blendBakedLighting;

        /// <summary> Set by the editor while it bakes Lighting Scenarios, so the controller does not switch them mid-bake. </summary>
        public static bool PauseBakedLightingBlend { get; set; }

        /// <summary>
        /// True when Adaptive Probe Volumes are running with the current quality level and the scene has
        /// baked data, so the controller blends Lighting Scenarios instead of relying on ambient light alone.
        /// </summary>
        public static bool BakedLightingAvailable
        {
            get
            {
                ProbeReferenceVolume probes = ProbeReferenceVolume.instance;
                return probes.isInitialized && probes.currentBakingSet != null;
            }
        }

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
            nextBakedLightingUpdate = 0f;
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

            if (driveAmbientLight)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = look.ambientSkyColor;
                RenderSettings.ambientEquatorColor = look.ambientEquatorColor;
                RenderSettings.ambientGroundColor = look.ambientGroundColor;
            }

            if (driveFog)
            {
                RenderSettings.fogColor = look.fogColor;
                RenderSettings.fogDensity = look.fogDensity;
            }

            SetShaderGlobals(look, sunDirection, moonDirection, daylight);
            Shader.SetGlobalFloat(SkyShaderProperties.TimeOfDay, timeOfDay);
            UpdateEvents(sunHeight);
            UpdateBakedLighting(force: !Application.isPlaying);
        }

        /// <summary>
        /// Blends the two baked Lighting Scenarios around the current time. Runs at most once per
        /// <see cref="bakedLightingUpdateInterval"/> in Play mode, and on every change in Edit mode.
        /// </summary>
        public void UpdateBakedLighting(bool force)
        {
            if (PauseBakedLightingBlend || !blendBakedLighting || bakedLightingTimes == null || bakedLightingTimes.Count == 0 || !BakedLightingAvailable)
            {
                return;
            }

            if (!force && Time.unscaledTime < nextBakedLightingUpdate)
            {
                return;
            }
            nextBakedLightingUpdate = Time.unscaledTime + bakedLightingUpdateInterval;

            if (!BakedLightingTime.FindBlend(bakedLightingTimes, timeOfDay, out BakedLightingTime from, out BakedLightingTime to, out float blend))
            {
                return;
            }

            ProbeReferenceVolume probes = ProbeReferenceVolume.instance;
            ProbeVolumeBakingSet bakingSet = probes.currentBakingSet;
            if (!IsBaked(bakingSet, from.scenario) || !IsBaked(bakingSet, to.scenario))
            {
                return;
            }

            // Switching the active scenario reloads probe data, so only do it when the time crosses a key.
            if (probes.lightingScenario != from.scenario)
            {
                probes.lightingScenario = from.scenario;
            }
            probes.BlendLightingScenario(to.scenario, blend);
        }

        private static bool ContainsScenario(IReadOnlyList<string> scenarios, string scenario)
        {
            for (int i = 0; i < scenarios.Count; i++)
            {
                if (scenarios[i] == scenario)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsBaked(ProbeVolumeBakingSet bakingSet, string scenario)
        {
            bool baked = !string.IsNullOrEmpty(scenario)
                         && ContainsScenario(bakingSet.lightingScenarios, scenario)
                         && bakingSet.HasBakedData(scenario);

            if (!baked && lastBakedLightingWarning != scenario)
            {
                lastBakedLightingWarning = scenario;
                Debug.LogWarning($"Cozy Sky: the Lighting Scenario \"{scenario}\" is not baked yet. " +
                                 "Press \"Bake Time of Day\" on the Sky Controller.", this);
            }
            return baked;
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

            Shader.SetGlobalFloat(SkyShaderProperties.Daylight, daylight);
            Shader.SetGlobalColor(SkyShaderProperties.SunColor, look.sunColor);
            Shader.SetGlobalColor(SkyShaderProperties.FogColor, look.fogColor);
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
