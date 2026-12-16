// This folder is compiled by the package's runtime assembly (the root asmdef),
// so Unity does not treat it as an Editor folder. The whole file stays inside
// UNITY_EDITOR so player builds still compile.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Finds the Cozy Lit shader (formerly "Cozy Surface Composite").
    /// Looks it up by the shader graph's GUID first, so it keeps working if the file is renamed or moved.
    /// </summary>
    public static class CozyLitShader
    {
        /// <summary>GUID of Sources/Shaders/Cozy Lit.shadergraph (was CozySurfaceComposite.shadergraph).</summary>
        public const string Guid = "d68fa224a7e945d5ab93ab426c6c6a12";

        // Shader Graph names a shader "<graph path>/<file name>". The graph's path is "Cozy Shaders".
        public const string ShaderName = "Cozy Shaders/Cozy Lit";
        public const string LegacyShaderName = "Cozy Shaders/CozySurfaceComposite";

        public static Shader Find()
        {
            Shader shader = null;
            string path = AssetDatabase.GUIDToAssetPath(Guid);
            if (!string.IsNullOrEmpty(path))
            {
                shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            }
            if (shader == null) shader = Shader.Find(ShaderName);
            if (shader == null) shader = Shader.Find(LegacyShaderName);
            return shader;
        }
    }

    /// <summary>
    /// Quiet Falls never uses URP Lit: every material a model file (FBX, OBJ, Blend, DAE...) creates on import
    /// is switched to Cozy Lit. The base color texture, color and normal map Unity read from the file are kept.
    /// Materials already extracted to .mat files are separate assets and are not touched.
    /// </summary>
    public class CozyLitModelImporter : AssetPostprocessor
    {
        // Bump this to make Unity reimport every model with the new rules.
        private const uint Version = 1;

        // Run after URP's own material description preprocessors, which fill in URP Lit first.
        private const int Order = 1000;

        public override uint GetVersion() => Version;
        public override int GetPostprocessOrder() => Order;

        private void OnPostprocessMaterial(Material material)
        {
            if (material == null || !(assetImporter is ModelImporter)) return;

            Shader cozyLit = CozyLitShader.Find();
            if (cozyLit == null)
            {
                Debug.LogWarning($"[Cozy Shaders] Cozy Lit shader not found while importing '{assetPath}'. " +
                                 "Use Tools > Shader Factory > Reimport Models as Cozy Lit once the shader has imported.");
                return;
            }
            if (material.shader == cozyLit) return;

            // Read what URP (or the legacy importer) took from the model file.
            Texture baseMap = GetTexture(material, "_BaseMap", "_MainTex");
            Vector2 tiling = GetTiling(material, "_BaseMap", "_MainTex");
            Color baseColor = GetColor(material, Color.white, "_BaseColor", "_Color");
            Texture normalMap = GetTexture(material, "_BumpMap", "_NormalMap");

            material.shader = cozyLit;
            material.shaderKeywords = new string[0]; // drop URP Lit keywords; Layer 2 and Bake Map start off
            material.renderQueue = -1;               // use the shader's queue (opaque)

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", baseMap);
                material.SetTextureScale("_BaseMap", tiling);
            }
            if (material.HasProperty("_Tint")) material.SetColor("_Tint", baseColor);
            if (material.HasProperty("_NormalMap")) material.SetTexture("_NormalMap", normalMap);
        }

        private static Texture GetTexture(Material m, params string[] names)
        {
            foreach (string n in names)
            {
                if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n);
            }
            return null;
        }

        private static Vector2 GetTiling(Material m, params string[] names)
        {
            foreach (string n in names)
            {
                if (m.HasProperty(n)) return m.GetTextureScale(n);
            }
            return Vector2.one;
        }

        private static Color GetColor(Material m, Color fallback, params string[] names)
        {
            foreach (string n in names)
            {
                if (m.HasProperty(n)) return m.GetColor(n);
            }
            return fallback;
        }

        [MenuItem("Tools/Shader Factory/Reimport Models as Cozy Lit")]
        private static void ReimportAllModels()
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter) paths.Add(path);
            }

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Debug.Log($"[Cozy Shaders] Reimported {paths.Count} model(s) with Cozy Lit.");
        }
    }
}
#endif
