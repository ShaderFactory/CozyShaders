using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Marks a light, such as a street lamp, as a night light. "Bake Ambient Occlusion" bakes it into the
    /// lightmap's green channel (the sky goes in the red one), and the Cozy shaders show it only between the
    /// Sky Controller's Night Lights hours, in the Sky Controller's Night Light Color. It costs nothing at
    /// runtime: the light itself is Baked, so it is not rendered live. Only static scenery (Contribute GI)
    /// receives it, the same as the ambient occlusion. Bake again after moving a lamp.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    [AddComponentMenu("Cozy Shaders/Cozy Night Light")]
    public class CozyNightLight : MonoBehaviour
    {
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
            Light lamp = GetComponent<Light>();
            if (lamp != null && lamp.lightmapBakeType != LightmapBakeType.Baked)
            {
                lamp.lightmapBakeType = LightmapBakeType.Baked;
                UnityEditor.EditorUtility.SetDirty(lamp);
            }
        }
#endif
    }
}
