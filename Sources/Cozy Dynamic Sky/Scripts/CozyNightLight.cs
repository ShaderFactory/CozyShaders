using System.Collections.Generic;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Marks a light, such as a street lamp, as a night light. "Bake Ambient Occlusion" bakes it into the
    /// lightmap's green channel (the sky goes in the red one), and the Cozy shaders show it only between the
    /// Sky Controller's Night Lights hours, in the Sky Controller's Night Light Color. The light itself is
    /// Baked, so it is not rendered live. Only static scenery (Contribute GI) receives it, the same as the
    /// ambient occlusion. Bake again after moving a lamp.
    ///
    /// The Sky Controller also sends the lamps' positions to the shaders, so that shaders with night light
    /// relief (the terrain, at Material Quality High) can shade their normal-map detail toward the lamps.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    [AddComponentMenu("Cozy Shaders/Cozy Night Light")]
    public class CozyNightLight : MonoBehaviour
    {
        /// <summary> Most lamps the shaders take at once; matches COZY_MAX_NIGHT_LIGHTS in CozyAmbientOcclusion.hlsl. </summary>
        public const int MaxShaderLights = 16;

        private static readonly List<CozyNightLight> enabledLights = new List<CozyNightLight>();
        private static readonly Vector4[] shaderPositions = new Vector4[MaxShaderLights];
        private static Vector3 sortOrigin;
        // Cached so sorting every frame allocates nothing.
        private static readonly System.Comparison<CozyNightLight> byDistanceToOrigin = CompareDistanceToOrigin;

        private Light lamp;

        private void OnEnable()
        {
            lamp = GetComponent<Light>();
            enabledLights.Add(this);
        }

        private void OnDisable()
        {
            enabledLights.Remove(this);
        }

        /// <summary>
        /// Sends the enabled night lights' positions and ranges to the shaders. With more lamps than the shaders
        /// take, the ones closest to <paramref name="viewerPosition"/> are sent.
        /// </summary>
        public static void SendToShaders(Vector3 viewerPosition)
        {
            if (enabledLights.Count > MaxShaderLights)
            {
                sortOrigin = viewerPosition;
                enabledLights.Sort(byDistanceToOrigin);
            }

            int count = Mathf.Min(enabledLights.Count, MaxShaderLights);
            for (int index = 0; index < count; index++)
            {
                CozyNightLight nightLight = enabledLights[index];
                float range = nightLight.lamp != null ? nightLight.lamp.range : 0f;
                Vector3 position = nightLight.transform.position;
                shaderPositions[index] = new Vector4(position.x, position.y, position.z, range);
            }

            // The array is always sent whole: Unity fixes a global array's size the first time it is set.
            Shader.SetGlobalVectorArray(SkyShaderProperties.NightLightPositions, shaderPositions);
            Shader.SetGlobalFloat(SkyShaderProperties.NightLightCount, count);
        }

        private static int CompareDistanceToOrigin(CozyNightLight a, CozyNightLight b)
        {
            float distanceA = (a.transform.position - sortOrigin).sqrMagnitude;
            float distanceB = (b.transform.position - sortOrigin).sqrMagnitude;
            return distanceA.CompareTo(distanceB);
        }

#if UNITY_EDITOR
        private void Reset()
        {
            MakeBaked();
        }

        private void OnValidate()
        {
            MakeBaked();
        }

        // A Realtime or Mixed lamp would also light the scene live, on top of the baked light.
        private void MakeBaked()
        {
            Light light = GetComponent<Light>();
            if (light != null && light.lightmapBakeType != LightmapBakeType.Baked)
            {
                light.lightmapBakeType = LightmapBakeType.Baked;
                UnityEditor.EditorUtility.SetDirty(light);
            }
        }
#endif
    }
}
