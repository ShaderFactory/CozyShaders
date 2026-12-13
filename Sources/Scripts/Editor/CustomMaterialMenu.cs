// This folder is compiled by the package's runtime assembly (the root asmdef),
// so Unity does not treat it as an Editor folder. The whole file, including the
// UnityEditor using, stays inside UNITY_EDITOR so player builds still compile.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Adds "Create > Shader Factory > Cozy Surface Material" to the Project window.
    /// </summary>
    public static class CustomMaterialMenu
    {
        // Shader Graph names a shader "<graph path>/<file name>". The graph's path is "Cozy Shaders".
        private const string SurfaceShaderName = "Cozy Shaders/CozySurfaceComposite";

        [MenuItem("Assets/Create/Shader Factory/Cozy Surface Material", false, 10)]
        public static void CreateCustomMaterial()
        {
            Shader shader = Shader.Find(SurfaceShaderName);
            if (shader == null)
            {
                Debug.LogError($"Shader '{SurfaceShaderName}' not found!");
                return;
            }

            Material material = new Material(shader);

            // Place it in the currently selected folder (or next to the selected asset).
            string folder = "Assets";
            if (Selection.activeObject != null)
            {
                string selectedPath = AssetDatabase.GetAssetPath(Selection.activeObject);
                if (System.IO.Directory.Exists(selectedPath))
                {
                    folder = selectedPath;
                }
                else if (!string.IsNullOrEmpty(selectedPath))
                {
                    folder = System.IO.Path.GetDirectoryName(selectedPath).Replace('\\', '/');
                }
            }

            string materialPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/New Cozy Surface Composite Material.mat");

            AssetDatabase.CreateAsset(material, materialPath);
            AssetDatabase.SaveAssets();

            // Select and ping the new material so it is easy to rename.
            Material createdMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = createdMaterial;
            EditorGUIUtility.PingObject(createdMaterial);
        }
    }
}
#endif
