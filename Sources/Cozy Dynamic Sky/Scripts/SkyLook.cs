using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Everything the sky looks like at one moment: a Sky Profile evaluated at a time of day.
    /// The Sky Controller blends two of these when it moves from one profile to another.
    /// </summary>
    public struct SkyLook
    {
        public Color zenithColor;
        public Color horizonColor;
        public Color groundColor;

        public Color sunColor;
        public float sunIntensity;
        public Color sunDiscColor;
        public float sunSize;
        public float sunDiscIntensity;

        public Color moonColor;
        public float moonIntensity;

        public Color ambientSkyColor;
        public Color ambientEquatorColor;
        public Color ambientGroundColor;

        public Color fogColor;
        public float fogDensity;

        public float starsIntensity;

        public float cloudDensity;
        public float cloudOpacity;
        public float cloudThickness;
        public float cloudContrast;
        public float cloudSpeed;
        public float cloudHeight;
        public float cloudCurvature;
        public float cloudFrequency;
        // Kept as a float so it can blend between profiles; the shader rounds it to whole layers.
        public float cloudLayers;
        public float cloudSilverLining;

        /// <summary> Blends every value from <paramref name="from"/> to <paramref name="to"/>. </summary>
        public static SkyLook Lerp(SkyLook from, SkyLook to, float amount)
        {
            float t = Mathf.Clamp01(amount);
            SkyLook result;

            result.zenithColor = Color.Lerp(from.zenithColor, to.zenithColor, t);
            result.horizonColor = Color.Lerp(from.horizonColor, to.horizonColor, t);
            result.groundColor = Color.Lerp(from.groundColor, to.groundColor, t);

            result.sunColor = Color.Lerp(from.sunColor, to.sunColor, t);
            result.sunIntensity = Mathf.Lerp(from.sunIntensity, to.sunIntensity, t);
            result.sunDiscColor = Color.Lerp(from.sunDiscColor, to.sunDiscColor, t);
            result.sunSize = Mathf.Lerp(from.sunSize, to.sunSize, t);
            result.sunDiscIntensity = Mathf.Lerp(from.sunDiscIntensity, to.sunDiscIntensity, t);

            result.moonColor = Color.Lerp(from.moonColor, to.moonColor, t);
            result.moonIntensity = Mathf.Lerp(from.moonIntensity, to.moonIntensity, t);

            result.ambientSkyColor = Color.Lerp(from.ambientSkyColor, to.ambientSkyColor, t);
            result.ambientEquatorColor = Color.Lerp(from.ambientEquatorColor, to.ambientEquatorColor, t);
            result.ambientGroundColor = Color.Lerp(from.ambientGroundColor, to.ambientGroundColor, t);

            result.fogColor = Color.Lerp(from.fogColor, to.fogColor, t);
            result.fogDensity = Mathf.Lerp(from.fogDensity, to.fogDensity, t);

            result.starsIntensity = Mathf.Lerp(from.starsIntensity, to.starsIntensity, t);

            result.cloudDensity = Mathf.Lerp(from.cloudDensity, to.cloudDensity, t);
            result.cloudOpacity = Mathf.Lerp(from.cloudOpacity, to.cloudOpacity, t);
            result.cloudThickness = Mathf.Lerp(from.cloudThickness, to.cloudThickness, t);
            result.cloudContrast = Mathf.Lerp(from.cloudContrast, to.cloudContrast, t);
            result.cloudSpeed = Mathf.Lerp(from.cloudSpeed, to.cloudSpeed, t);
            result.cloudHeight = Mathf.Lerp(from.cloudHeight, to.cloudHeight, t);
            result.cloudCurvature = Mathf.Lerp(from.cloudCurvature, to.cloudCurvature, t);
            result.cloudFrequency = Mathf.Lerp(from.cloudFrequency, to.cloudFrequency, t);
            result.cloudLayers = Mathf.Lerp(from.cloudLayers, to.cloudLayers, t);
            result.cloudSilverLining = Mathf.Lerp(from.cloudSilverLining, to.cloudSilverLining, t);

            return result;
        }
    }
}
