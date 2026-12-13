using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Sits on the directional light (the sun). Sends the sun direction to the sky material
    /// and drives fog, sun intensity and, optionally, ambient light and sun color from gradients.
    /// </summary>
    [ExecuteInEditMode]
    public class MainLightDirection : MonoBehaviour
    {
        [Header("Settings")]
        [Range(0, 1)] public float fogAmount;
        [Range(0, 1)] public float fogLuminosity;
        [Range(0, 1)] public float fogWashOut;
        public float sunIntensity = 1f;

        /// <summary>
        /// When on, ambient light (Trilight) and the sun color follow the gradients below.
        /// It is off for components saved before this option existed, so older scenes keep
        /// their own ambient settings and light color. Newly added components turn it on in Reset().
        /// </summary>
        [Tooltip("Drive ambient light (Trilight) and the sun color from the gradients.")]
        [SerializeField] private bool driveLightingFromGradients;

        [Header("Gradients (evaluated by day/night ratio)")]
        // Older versions of this script called the fog gradient "horizonGradient".
        [FormerlySerializedAs("horizonGradient")]
        [SerializeField] private Gradient fogGradient = GradientFactory.CreateFogGradient();
        [SerializeField] private Gradient skyGradient = new Gradient();
        [SerializeField] private Gradient equatorGradient = new Gradient();
        [SerializeField] private Gradient groundGradient = new Gradient();
        [SerializeField] private Gradient sunColorGradient = GradientFactory.CreateSunColorGradient();

        [Header("Read Only")]
        [SerializeField] private float DayNightRatio;

        [Header("References")]
        [SerializeField] private Material skyMaterial;
        [SerializeField] private Light lightComponent;
        [SerializeField] private SimpleSunRotate sunRotate;
        [SerializeField] private Material poleLightMaterial;

        [Header("Curves")]
        public AnimationCurve sunsetDisappearanceCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Lights")]
        public List<Light> poleLights = new List<Light>();

        /// <summary> Called by Unity only when the component is first added (or reset from the menu). </summary>
        private void Reset()
        {
            driveLightingFromGradients = true;
            fogGradient = GradientFactory.CreateFogGradient();
            sunColorGradient = GradientFactory.CreateSunColorGradient();
            lightComponent = GetComponent<Light>();
        }

        private void OnEnable()
        {
            Tick();
        }

        private void OnValidate()
        {
            Tick();
        }

        private void Update()
        {
            // Runs in Edit Mode too (ExecuteInEditMode), so rotating the light updates the sky live.
            Tick();
        }

        private void Tick()
        {
            // The sky shader reads the sun direction from this material property.
            if (skyMaterial != null)
            {
                skyMaterial.SetVector("_MainLightDirection", transform.forward);
            }

            // 0 at noon (sun pointing straight down), 1 at midnight (sun pointing straight up).
            float dot = Vector3.Dot(transform.forward, Vector3.up);
            DayNightRatio = Mathf.Clamp01(Mathf.InverseLerp(-1f, 1f, dot));

            if (lightComponent != null && sunsetDisappearanceCurve != null)
            {
                lightComponent.intensity = sunsetDisappearanceCurve.Evaluate(DayNightRatio) * sunIntensity;
            }

            if (driveLightingFromGradients)
            {
                SetAmbientAndSunColor();
            }

            SetFogColor();
            LightLogic();

            DynamicGI.UpdateEnvironment();
        }

        /// <summary> Overrides the global ambient light (RenderSettings) and the sun color. </summary>
        private void SetAmbientAndSunColor()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            if (skyGradient != null) RenderSettings.ambientSkyColor = skyGradient.Evaluate(DayNightRatio);
            if (equatorGradient != null) RenderSettings.ambientEquatorColor = equatorGradient.Evaluate(DayNightRatio);
            if (groundGradient != null) RenderSettings.ambientGroundColor = groundGradient.Evaluate(DayNightRatio);

            if (lightComponent != null && sunColorGradient != null)
            {
                lightComponent.color = sunColorGradient.Evaluate(DayNightRatio);
            }
        }

        /// <summary> Overrides the global fog color and density (RenderSettings). </summary>
        private void SetFogColor()
        {
            if (fogGradient == null)
            {
                return;
            }

            Color rawHorizonColor = fogGradient.Evaluate(DayNightRatio);
            Color horizonColorDarkened = rawHorizonColor * fogLuminosity;
            Color grey = new Color(fogWashOut, fogWashOut, fogWashOut, 1f);

            RenderSettings.fogColor = horizonColorDarkened + grey;
            RenderSettings.fogDensity = fogAmount * 0.2f;
        }

        /// <summary> Turns street-pole lights (and their emissive material) on at night. </summary>
        private void LightLogic()
        {
            if (poleLights == null)
            {
                return;
            }

            bool isNight = DayNightRatio > 0.6f;

            foreach (Light light in poleLights)
            {
                if (light != null)
                {
                    light.enabled = isNight;
                }
            }

            if (poleLightMaterial != null && poleLights.Count > 0)
            {
                if (isNight)
                {
                    poleLightMaterial.EnableKeyword("_EMISSION");
                }
                else
                {
                    poleLightMaterial.DisableKeyword("_EMISSION");
                }
            }
        }
    }
}
