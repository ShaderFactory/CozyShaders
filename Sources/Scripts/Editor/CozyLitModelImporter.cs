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
    /// Finds the Cozy Foliage shader (fluffy tree leaves), by GUID first like <see cref="CozyLitShader"/>.
    /// </summary>
    public static class CozyFoliageShader
    {
        /// <summary>GUID of Sources/Shaders/Cozy Foliage.shadergraph.</summary>
        public const string Guid = "39ede09f3cbb42709580ca3f49f2b8e5";
        public const string ShaderName = "Cozy Shaders/Cozy Foliage";

        /// <summary>Model materials whose name contains this word get Cozy Foliage instead of Cozy Lit.</summary>
        public const string MaterialNameKeyword = "Foliage";

        public static Shader Find()
        {
            Shader shader = null;
            string path = AssetDatabase.GUIDToAssetPath(Guid);
            if (!string.IsNullOrEmpty(path))
            {
                shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            }
            if (shader == null) shader = Shader.Find(ShaderName);
            return shader;
        }

        public static bool IsFoliageMaterialName(string materialName)
        {
            return !string.IsNullOrEmpty(materialName) &&
                   materialName.IndexOf(MaterialNameKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// Model materials whose name contains "Foliage" (the leaves of trees made by the Blender tree creator) are
    /// switched to Cozy Foliage on import, keeping the base color texture and color Unity read from the file.
    /// Other model materials are left as Unity imports them: Cozy Lit expects UV0 in meters (Quiet Falls asset
    /// pipeline), so switching ordinary models to it scrambles their textures.
    /// Materials already extracted to .mat files are separate assets and are not touched.
    /// </summary>
    public class CozyLitModelImporter : AssetPostprocessor
    {
        // Bump this to make Unity reimport every model with the new rules.
        // 2: switched every model material in OnPreprocessMaterialDescription (OnPostprocessMaterial is never
        //    called for model materials in Unity 6, so version 1 did nothing). That broke ordinary models.
        // 3: only "Foliage" materials are switched; reimporting puts other models back on what Unity made.
        private const uint Version = 3;

        // Set to true again only together with a conversion that handles ordinary UVs.
        private const bool ConvertOtherMaterialsToCozyLit = false;

        // Run after URP's own material description preprocessors, which fill in URP Lit first.
        private const int Order = 1000;

        public override uint GetVersion() => Version;
        public override int GetPostprocessOrder() => Order;

        // Model importers build their materials from the file's material descriptions. URP's preprocessor
        // (lower order) has already made the material URP Lit with the file's textures and colors when this runs.
        private void OnPreprocessMaterialDescription(
            UnityEditor.AssetImporters.MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (material == null || !(assetImporter is ModelImporter)) return;

            string materialName = !string.IsNullOrEmpty(description.materialName) ? description.materialName : material.name;
            bool isFoliage = CozyFoliageShader.IsFoliageMaterialName(materialName);
            if (!isFoliage && !ConvertOtherMaterialsToCozyLit) return;
            Shader cozyShader = isFoliage ? CozyFoliageShader.Find() : CozyLitShader.Find();
            if (cozyShader == null)
            {
                string shaderName = isFoliage ? CozyFoliageShader.ShaderName : CozyLitShader.ShaderName;
                Debug.LogWarning($"[Cozy Shaders] {shaderName} shader not found while importing '{assetPath}'. " +
                                 "Use Tools > Shader Factory > Reimport Models as Cozy Lit once the shader has imported.");
                return;
            }
            if (material.shader == cozyShader) return;

            // Read what URP (or the legacy importer) took from the model file.
            Texture baseMap = GetTexture(material, "_BaseMap", "_MainTex");
            Vector2 tiling = GetTiling(material, "_BaseMap", "_MainTex");
            Color baseColor = GetColor(material, Color.white, "_BaseColor", "_Color");
            Texture normalMap = GetTexture(material, "_BumpMap", "_NormalMap");

            material.shader = cozyShader;
            material.shaderKeywords = new string[0]; // drop URP Lit keywords; Layer 2 and Bake Map start off
            material.renderQueue = -1;               // use the shader's queue (opaque, or alpha test for foliage)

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
