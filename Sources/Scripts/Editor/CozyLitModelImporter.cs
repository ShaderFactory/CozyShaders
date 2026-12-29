// This folder is compiled by the package's runtime assembly (the root asmdef),
// so Unity does not treat it as an Editor folder. The whole file stays inside
// UNITY_EDITOR so player builds still compile.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Loads a Cozy shader by its shader graph's GUID first, so it keeps working if the file is renamed or moved,
    /// then by shader name. (Shader.Find does not see a shader imported in the same import pass.)
    /// </summary>
    internal static class CozyShaderLookup
    {
        public static Shader Find(string guid, params string[] shaderNames)
        {
            Shader shader = null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(path))
            {
                shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            }
            foreach (string name in shaderNames)
            {
                if (shader == null) shader = Shader.Find(name);
            }
            return shader;
        }
    }

    /// <summary>
    /// Cozy Lit: the default Cozy material, which every imported model gets. One color map on UV0 as the model
    /// has it, one normal map, roughness and metal, lit by Cozy Lighting.
    /// (Until 0.17 this file was "CozySurface"; the layered asset shader that was called Cozy Lit is now Cozy Asset.)
    /// </summary>
    public static class CozyLitShader
    {
        /// <summary>GUID of Sources/Shaders/Cozy Lit.shadergraph (was CozySurface.shadergraph).</summary>
        public const string Guid = "3bdff4f73b3209e44b2fba80d0847867";

        // Shader Graph names a shader "<graph path>/<file name>". The graph's path is "Cozy Shaders".
        public const string ShaderName = "Cozy Shaders/Cozy Lit";

        // Property names of Cozy Lit.
        public const string BaseMapProperty = "_BaseColor"; // a texture, despite the name (kept for old materials)
        public const string TintProperty = "_Tint";
        public const string NormalMapProperty = "_Normal_Map";
        public const string RoughnessProperty = "_Roughness";
        public const string MetallicProperty = "_Metallic_Value";

        public static Shader Find() => CozyShaderLookup.Find(Guid, ShaderName);
    }

    /// <summary>
    /// Cozy Asset: the layered shader for Quiet Falls pipeline assets (UV0 in meters, Tile Size, two height
    /// blended layers, bake map). Its materials are made by the Quiet Falls asset importer, never from a model file.
    /// (Until 0.17 it was called Cozy Lit, and before 0.16 Cozy Surface Composite.)
    /// </summary>
    public static class CozyAssetShader
    {
        /// <summary>GUID of Sources/Shaders/Cozy Asset.shadergraph (was Cozy Lit / CozySurfaceComposite.shadergraph).</summary>
        public const string Guid = "d68fa224a7e945d5ab93ab426c6c6a12";
        public const string ShaderName = "Cozy Shaders/Cozy Asset";

        public static Shader Find() => CozyShaderLookup.Find(Guid, ShaderName);
    }

    /// <summary>
    /// Finds the Cozy Foliage shader (fluffy tree leaves).
    /// </summary>
    public static class CozyFoliageShader
    {
        /// <summary>GUID of Sources/Shaders/Cozy Foliage.shadergraph.</summary>
        public const string Guid = "39ede09f3cbb42709580ca3f49f2b8e5";
        public const string ShaderName = "Cozy Shaders/Cozy Foliage";

        public static Shader Find() => CozyShaderLookup.Find(Guid, ShaderName);
    }

    /// <summary>
    /// The material custom property, written into the FBX by the Blender add-on, that says which Cozy shader
    /// a model material gets. In Blender: Material Properties > Custom Properties, "CozyShader" = "Foliage"
    /// (the FBX must be exported with Custom Properties on). A material without it gets Cozy Lit.
    /// </summary>
    public static class CozyShaderProperty
    {
        public const string Name = "CozyShader";
        public const string Lit = "Lit";
        public const string Foliage = "Foliage";

        /// <summary>The property's value for this material, or null when the file does not set it.</summary>
        public static string Read(MaterialDescription description)
        {
            if (description.TryGetProperty(Name, out string value) && !string.IsNullOrEmpty(value))
            {
                return value.Trim();
            }
            return null;
        }
    }

    /// <summary>
    /// Quiet Falls never uses URP Lit. On import of a model file (FBX, OBJ, Blend, DAE...):
    /// - every material the model creates becomes Cozy Lit, keeping the base color texture, color, normal map,
    ///   smoothness and metallic Unity read from the file; a material whose "CozyShader" custom property is
    ///   "Foliage" (leaves from the Blender tree creator) becomes Cozy Foliage instead;
    /// - meshes with no second UV set get lightmap UVs. The Cozy shaders read their ambient occlusion (and the night
    ///   lights) from the lightmap, and without lightmap UVs Unity bakes a static model on its texture UVs, which
    ///   overlap: the bake then lands on the wrong faces and the whole model looks scrambled.
    /// Materials already extracted to .mat files are separate assets and are not touched.
    /// </summary>
    public class CozyLitModelImporter : AssetPostprocessor
    {
        // Bump this to make Unity reimport every model with the new rules.
        // 2: switched every model material in OnPreprocessMaterialDescription (OnPostprocessMaterial is never
        //    called for model materials in Unity 6, so version 1 did nothing). Used the layered asset shader.
        // 3: only "Foliage" materials were switched.
        // 4: every material becomes the new, ordinary-UV Cozy Lit; meshes without UV1 get lightmap UVs.
        // 5: the shader comes from the material's "CozyShader" custom property, not from its name.
        private const uint Version = 5;

        // Run after URP's own material description preprocessors, which fill in URP Lit first.
        private const int Order = 1000;

        public override uint GetVersion() => Version;
        public override int GetPostprocessOrder() => Order;

        // Model importers build their materials from the file's material descriptions. URP's preprocessor
        // (lower order) has already made the material URP Lit with the file's textures and colors when this runs.
        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (material == null || !(assetImporter is ModelImporter)) return;

            string cozyShader = CozyShaderProperty.Read(description);
            if (string.Equals(cozyShader, CozyShaderProperty.Foliage, System.StringComparison.OrdinalIgnoreCase))
            {
                ConvertToFoliage(material);
                return;
            }

            if (cozyShader != null && !string.Equals(cozyShader, CozyShaderProperty.Lit, System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning($"[Cozy Shaders] '{assetPath}': material '{description.materialName}' has " +
                                 $"{CozyShaderProperty.Name} = \"{cozyShader}\", which is not \"{CozyShaderProperty.Lit}\" " +
                                 $"or \"{CozyShaderProperty.Foliage}\". Using Cozy Lit.");
            }
            ConvertToCozyLit(material);
        }

        private void ConvertToCozyLit(Material material)
        {
            if (!ConvertMaterialToCozyLit(material)) WarnMissing(CozyLitShader.ShaderName);
        }

        /// <summary>
        /// Switches a material to Cozy Lit, keeping its color texture, color, normal map, roughness and metal.
        /// Reads URP Lit, Built-in Standard and Cozy Asset property names. Returns false if Cozy Lit is missing.
        /// </summary>
        public static bool ConvertMaterialToCozyLit(Material material)
        {
            Shader cozyLit = CozyLitShader.Find();
            if (cozyLit == null) return false;
            if (material.shader == cozyLit) return true;

            // Read what URP (or the legacy importer, or Cozy Asset) has.
            Texture baseMap = GetTexture(material, "_BaseMap", "_MainTex");
            Color baseColor = GetColor(material, Color.white, "_BaseColor", "_Color", "_Tint");
            Texture normalMap = GetTexture(material, "_BumpMap", "_NormalMap");
            float roughness = material.HasProperty("_Roughness") && !material.HasProperty("_Smoothness")
                ? material.GetFloat("_Roughness")
                : 1f - GetFloat(material, 0.2f, "_Smoothness", "_Glossiness");
            float metallic = GetFloat(material, 0f, "_Metallic");

            material.shader = cozyLit;
            material.shaderKeywords = new string[0]; // drop URP Lit keywords
            material.renderQueue = -1;               // use the shader's queue (opaque)

            SetTexture(material, CozyLitShader.BaseMapProperty, baseMap);
            SetColor(material, CozyLitShader.TintProperty, baseColor);
            SetTexture(material, CozyLitShader.NormalMapProperty, normalMap);
            SetFloat(material, CozyLitShader.RoughnessProperty, roughness);
            SetFloat(material, CozyLitShader.MetallicProperty, metallic);
            return true;
        }

        [MenuItem("Tools/Shader Factory/Convert Selected Materials to Cozy Lit")]
        private static void ConvertSelectedMaterials()
        {
            int converted = 0;
            foreach (Material material in Selection.GetFiltered<Material>(SelectionMode.Assets))
            {
                if (!AssetDatabase.IsOpenForEdit(material)) continue;
                Undo.RecordObject(material, "Convert to Cozy Lit");
                if (ConvertMaterialToCozyLit(material))
                {
                    EditorUtility.SetDirty(material);
                    converted++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cozy Shaders] Converted {converted} material(s) to Cozy Lit.");
        }

        private void ConvertToFoliage(Material material)
        {
            Shader foliage = CozyFoliageShader.Find();
            if (foliage == null)
            {
                WarnMissing(CozyFoliageShader.ShaderName);
                return;
            }
            if (material.shader == foliage) return;

            Texture baseMap = GetTexture(material, "_BaseMap", "_MainTex");
            Vector2 tiling = GetTiling(material, "_BaseMap", "_MainTex");

            // The Leaf Color is left at the shader's neutral default: the artist picks it in the material. The
            // model's own color is usually white or a stand-in, not the intended leaf color.
            material.shader = foliage;
            material.shaderKeywords = new string[0];
            material.renderQueue = -1; // the shader's queue (alpha test)

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", baseMap);
                material.SetTextureScale("_BaseMap", tiling);
            }
        }

        // Lightmap UVs for meshes that have none (see the class summary for why the Cozy shaders need them).
        // Models that already have a UV1, like Quiet Falls pipeline assets (UV1 is their bake UV), keep it.
        private void OnPostprocessModel(GameObject root)
        {
            var modelImporter = assetImporter as ModelImporter;
            if (modelImporter == null || modelImporter.generateSecondaryUV) return;

            var meshes = new HashSet<Mesh>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null) meshes.Add(filter.sharedMesh);
            }
            foreach (SkinnedMeshRenderer skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.sharedMesh != null) meshes.Add(skinned.sharedMesh);
            }

            foreach (Mesh mesh in meshes)
            {
                var secondUvs = new List<Vector2>();
                mesh.GetUVs(1, secondUvs);
                if (secondUvs.Count > 0) continue;
                Unwrapping.GenerateSecondaryUVSet(mesh);
            }
        }

        private void WarnMissing(string shaderName)
        {
            Debug.LogWarning($"[Cozy Shaders] {shaderName} shader not found while importing '{assetPath}'. " +
                             "Use Tools > Shader Factory > Reimport Models as Cozy Lit once the shader has imported.");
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

        private static float GetFloat(Material m, float fallback, params string[] names)
        {
            foreach (string n in names)
            {
                if (m.HasProperty(n)) return m.GetFloat(n);
            }
            return fallback;
        }

        private static void SetTexture(Material m, string name, Texture value)
        {
            if (m.HasProperty(name)) m.SetTexture(name, value);
        }

        private static void SetColor(Material m, string name, Color value)
        {
            if (m.HasProperty(name)) m.SetColor(name, value);
        }

        private static void SetFloat(Material m, string name, float value)
        {
            if (m.HasProperty(name)) m.SetFloat(name, value);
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
