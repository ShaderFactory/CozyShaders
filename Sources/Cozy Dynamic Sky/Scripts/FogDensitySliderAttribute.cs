using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Shows a fog density as a 0 to 1 slider: 0 is no fog and 1 is a density of <see cref="MaxDensity"/>.
    /// Exponential fog densities that look right are tiny numbers (around 0.001 to 0.01), which are hard to
    /// pick by hand. Only the Inspector changes: the field still stores the real density that Unity's fog uses.
    /// </summary>
    public class FogDensitySliderAttribute : PropertyAttribute
    {
        /// <summary> Fog density at the right end of the slider. </summary>
        public const float MaxDensity = 0.01f;
    }

#if UNITY_EDITOR
    // Compiled by the package's runtime assembly, so the drawer stays inside UNITY_EDITOR (see AGENTS.md).
    [CustomPropertyDrawer(typeof(FogDensitySliderAttribute))]
    public class FogDensitySliderDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Float)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            label = EditorGUI.BeginProperty(position, label, property);
            float slider = property.floatValue / FogDensitySliderAttribute.MaxDensity;

            // Densities above the slider's range (set from code) stay as they are until the slider is moved.
            EditorGUI.BeginChangeCheck();
            slider = EditorGUI.Slider(position, label, Mathf.Clamp01(slider), 0f, 1f);
            if (EditorGUI.EndChangeCheck())
            {
                property.floatValue = slider * FogDensitySliderAttribute.MaxDensity;
            }
            EditorGUI.EndProperty();
        }
    }
#endif
}
