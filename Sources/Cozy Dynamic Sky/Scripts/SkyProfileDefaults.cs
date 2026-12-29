using System;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Starting values for a new Sky Profile. They reproduce the look the Cozy Dynamic Sky had before
    /// the Sky Controller existed: the sample scene's gradients, the sky material's colors and the
    /// horizon gradient that used to be baked into the shader.
    ///
    /// Those old gradients were indexed by sun height (0 = sun straight down at noon, 1 = midnight).
    /// Profile gradients are indexed by time of day instead (0 = midnight, 0.5 = noon, 1 = midnight),
    /// so each default is the old gradient sampled at a few times of day.
    /// </summary>
    public static class SkyProfileDefaults
    {
        // Times of day (as a fraction of 24 hours) used as gradient keys: night, dawn, sunrise,
        // noon, sunset, dusk, night. Unity gradients hold at most 8 keys.
        private static readonly float[] DayKeyTimes = { 0f, 0.2f, 0.26f, 0.5f, 0.74f, 0.8f, 1f };

        // The sun is only above the horizon between 6:00 and 18:00, so its color only needs keys there.
        private static readonly float[] SunKeyTimes = { 0.25f, 0.315f, 0.352f, 0.373f, 0.627f, 0.648f, 0.685f, 0.75f };

        public static readonly Color SunDiscColor = new Color(1f, 0.68f, 0f, 1f);
        public const float SunSize = 0.05f;
        public const float SunDiscIntensity = 9f;
        public const float SunIntensity = 1f;
        public static readonly Color MoonDiscColor = Color.white;
        public const float MoonSize = 0.035f;
        public const float MoonDiscIntensity = 1f;
        public static readonly Color SunGlowColor = new Color(1f, 0.82f, 0.55f, 1f);
        public const float SunGlowSize = 10f;
        public const float SunGlowStrength = 0.7f;
        public static readonly Color MoonGlowColor = new Color(0.7f, 0.8f, 1f, 1f);
        public const float MoonGlowSize = 8f;
        public const float MoonGlowStrength = 0.35f;
        public static readonly Color MoonColor = new Color(0.55f, 0.65f, 1f, 1f);
        public const float MoonIntensity = 0.15f;
        public const float FogDensity = 0.0062f;

        public static Gradient CreateZenithGradient()
        {
            Color day = new Color(0.5803921f, 0.8470588f, 1f);
            Color night = new Color(0.10980386f, 0.26666668f, 0.43529406f);
            return FromSunHeight(height => Color.Lerp(day, night, height), DayKeyTimes);
        }

        public static Gradient CreateHorizonGradient()
        {
            // The gradient that was baked into the shader's "Colors Over Time" sub-graph.
            Gradient old = MakeGradient(
                (0f, new Color(0.2971698f, 0.6171854f, 1f)),
                (0.3794156f, new Color(1f, 0.3272367f, 0f)),
                (0.5058824f, new Color(1f, 0.2327223f, 0f)),
                (0.7882353f, new Color(0.1785802f, 0.0662157f, 0.4528302f)),
                (0.9529412f, new Color(0.0200249f, 0.06573f, 0.4716981f)));
            return FromSunHeight(old.Evaluate, DayKeyTimes);
        }

        public static Gradient CreateGroundGradient()
        {
            return MakeGradient((0f, Color.black), (1f, Color.black));
        }

        public static Gradient CreateSunColorGradient()
        {
            Gradient old = MakeGradient(
                (0f, Color.white),
                (0.15f, Color.white),
                (0.2f, new Color(1f, 0.9137255f, 0.79607844f)),
                (0.3f, new Color(1f, 0.68235296f, 0f)));
            return FromSunHeight(old.Evaluate, SunKeyTimes);
        }

        public static Gradient CreateAmbientSkyGradient()
        {
            Gradient old = MakeGradient(
                (0f, new Color(0.38470098f, 0.5290209f, 0.6132076f)),
                (0.5f, new Color(0f, 0.5608261f, 0.7058824f)),
                (1f, new Color(0.13501246f, 0.29718956f, 0.7735849f)));
            return FromSunHeight(old.Evaluate, DayKeyTimes);
        }

        public static Gradient CreateAmbientEquatorGradient()
        {
            Gradient old = MakeGradient(
                (0f, new Color(0.5218049f, 0.68258005f, 0.7735849f)),
                (0.309f, new Color(0.21502315f, 0.26931292f, 0.3018868f)),
                (0.476f, new Color(0.3207547f, 0.23042144f, 0.21635813f)),
                (0.721f, new Color(0.4056604f, 0.12820399f, 0.23731597f)),
                (1f, new Color(0.05562477f, 0.16283377f, 0.4716981f)));
            return FromSunHeight(old.Evaluate, DayKeyTimes);
        }

        public static Gradient CreateAmbientGroundGradient()
        {
            Gradient old = MakeGradient(
                (0f, new Color(0.078097194f, 0.254717f, 0.15536836f)),
                (0.8f, new Color(0.087620154f, 0.103773594f, 0.02300641f)),
                (1f, new Color(0.028301895f, 0.005473479f, 0.01643112f)));
            return FromSunHeight(old.Evaluate, DayKeyTimes);
        }

        /// <summary> Cloud layers from the bottom (soft blue shade) to the top (warm white). </summary>
        public static Gradient CreateCloudLayerGradient()
        {
            return MakeGradient(
                (0f, Hex("#A9BFDB")),
                (0.35f, Hex("#CFDCEB")),
                (0.7f, Hex("#F3F1EC")),
                (1f, Hex("#FFFBF0")));
        }

        public static Gradient CreateFogGradient()
        {
            Gradient old = MakeGradient(
                (0f, Hex("#FFFFFF")),
                (0.2f, Hex("#F7D6D6")),
                (0.379f, Hex("#FFAE1F")),
                (0.506f, Hex("#FFA58A")),
                (0.788f, Hex("#2E1173")),
                (1f, Hex("#051178")));

            // The old fog color was "gradient * luminosity + wash out"; the sample scene used 0.739 and 0.18.
            const float luminosity = 0.739f;
            const float washOut = 0.18f;
            return FromSunHeight(height =>
            {
                Color color = old.Evaluate(height) * luminosity;
                return new Color(color.r + washOut, color.g + washOut, color.b + washOut, 1f);
            }, DayKeyTimes);
        }

        /// <summary>
        /// Sun height the old sky used for a time of day: 0 at noon, 1 at midnight, 0.5 at 6:00 and 18:00.
        /// </summary>
        private static float SunHeightAt(float dayFraction)
        {
            return (Mathf.Cos(dayFraction * 2f * Mathf.PI) + 1f) * 0.5f;
        }

        private static Gradient FromSunHeight(Func<float, Color> colorAtSunHeight, float[] dayFractions)
        {
            GradientColorKey[] colorKeys = new GradientColorKey[dayFractions.Length];
            for (int i = 0; i < dayFractions.Length; i++)
            {
                Color color = colorAtSunHeight(SunHeightAt(dayFractions[i]));
                color.a = 1f;
                colorKeys[i] = new GradientColorKey(color, dayFractions[i]);
            }

            Gradient gradient = new Gradient();
            gradient.SetKeys(colorKeys, OpaqueAlphaKeys());
            return gradient;
        }

        private static Gradient MakeGradient(params (float time, Color color)[] keys)
        {
            GradientColorKey[] colorKeys = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                colorKeys[i] = new GradientColorKey(keys[i].color, keys[i].time);
            }

            Gradient gradient = new Gradient();
            gradient.SetKeys(colorKeys, OpaqueAlphaKeys());
            return gradient;
        }

        private static GradientAlphaKey[] OpaqueAlphaKeys()
        {
            return new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }
    }
}
