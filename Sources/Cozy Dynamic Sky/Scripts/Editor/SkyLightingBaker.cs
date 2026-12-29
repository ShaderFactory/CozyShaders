#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// "Bake Ambient Occlusion": bakes lightmaps that hold only how much sky each texel sees. The bake runs
    /// under a plain white sky with no baked lights, so a texel open to the whole sky gets 1 and a texel
    /// under a roof gets close to 0. The Cozy shaders (CozyLitBehaviour) multiply that by the live ambient
    /// colours the Sky Controller sets, so shaded spots stay darker while their colour follows the time of
    /// day. Nothing bounces, and the sun and moon stay Realtime lights.
    ///
    /// The sky is baked pure red, so the occlusion lives in the red channel. Lights marked with
    /// <see cref="CozyNightLight"/> (street lamps) are baked pure green at the same time, which keeps them in
    /// the green channel: the shaders add that, in the Sky Controller's night light color, only at night.
    /// </summary>
    public static class SkyLightingBaker
    {
        // Serialized field on UniversalRenderPipelineAsset (its setter is internal). Lightmaps work with
        // Light Probe Groups; Adaptive Probe Volumes would take over the indirect light of dynamic objects.
        private const string LightProbeSystemField = "m_LightProbeSystem";
        private const int LightProbeGroupsValue = 0;

        // Bake progress, shown by the Sky Controller Inspector.
        public static bool IsBaking => bake != null;
        public static string Status { get; private set; } = "";

        private class BakeState
        {
            public SkyController controller;
            public bool started;
            // BakeAsync can return before the bake shows as running, so the bake only counts as done
            // once it has been seen running (or never started within a few seconds).
            public bool seenRunning;
            public double startedAt;
            public int framesToWait;

            // Render settings the bake replaces with a white sky, put back afterwards.
            public AmbientMode ambientMode;
            public Color ambientLight;
            public float ambientIntensity;

            // Night lights are baked green for the bake only; their own colors are put back afterwards.
            public List<(Light lamp, Color color)> nightLights = new List<(Light lamp, Color color)>();

            // The lightmapper drops a terrain whose material is not Terrain-compatible ("Instance with no
            // materials was removed from light baking input"). During the bake those terrains get URP's
            // Terrain Lit material; their own material is put back afterwards. The lightmap does not depend
            // on the material, only on the shape, so the Cozy terrain shader reads it as usual.
            public List<(Terrain terrain, Material material)> terrainMaterials = new List<(Terrain terrain, Material material)>();
            public Material bakeTerrainMaterial;
        }

        private static BakeState bake;

        // ---------------------------------------------------------------- Checks

        /// <summary> What still has to be set up before baking, in words an artist can act on. </summary>
        public static List<string> FindSetupProblems(SkyController controller)
        {
            List<string> problems = new List<string>();
            Scene scene = controller.gameObject.scene;

            if (UsesAdaptiveProbeVolumes(GraphicsSettings.currentRenderPipeline))
            {
                problems.Add("The current URP asset uses Adaptive Probe Volumes; lightmapped occlusion needs Light Probe Groups.");
            }

            if (!Lightmapping.TryGetLightingSettings(out LightingSettings settings))
            {
                problems.Add("The scene has no Lighting Settings asset.");
            }
            else if (!settings.bakedGI)
            {
                problems.Add("Lighting Settings need Baked Global Illumination on.");
            }
            else if (settings.maxBounces > 1)
            {
                problems.Add("Lighting Settings bounce light (Max Bounces above 1), which tints the occlusion.");
            }

            int probeReceivers = FindStaticRenderers(scene, ReceiveGI.LightProbes).Count;
            if (probeReceivers > 0)
            {
                problems.Add($"{probeReceivers} static renderer(s) receive Global Illumination from Light Probes. They should use Lightmaps.");
            }

            // Terrains are baked like any static object, but only when they are marked Contribute GI.
            int skippedTerrains = FindTerrainsWithoutGI(scene).Count;
            if (skippedTerrains > 0)
            {
                problems.Add($"{skippedTerrains} terrain(s) are not Static (Contribute GI), so they get no ambient occlusion. Baking sets that up.");
            }

            int strayLights = CountStrayBakedLights(scene, controller);
            if (strayLights > 0)
            {
                problems.Add($"{strayLights} Baked or Mixed light(s) without Cozy Night Light would mix into the occlusion. Add Cozy Night Light to them or make them Realtime.");
            }

            if (IsBaked(controller.SunLight) || IsBaked(controller.MoonLight))
            {
                problems.Add("The sun and moon should be Realtime lights, so nothing of them gets baked.");
            }

            return problems;
        }

        /// <summary> One line about the current bake, for the Inspector. </summary>
        public static string DescribeBake()
        {
            return LightmapSettings.lightmaps.Length > 0
                ? "Ambient occlusion is baked. Bake again after moving static objects."
                : "Ambient occlusion is not baked yet. Mark the scenery Static (Contribute GI) first.";
        }

        // ---------------------------------------------------------------- Setup

        /// <summary> Sets up everything <see cref="FindSetupProblems"/> reports. Returns false if it could not. </summary>
        public static bool SetUp(SkyController controller)
        {
            Scene scene = controller.gameObject.scene;
            if (string.IsNullOrEmpty(scene.path))
            {
                if (!EditorSceneManager.SaveScene(scene))
                {
                    Status = "Save the scene first: the lightmaps are stored next to it.";
                    return false;
                }
            }

            if (UsesAdaptiveProbeVolumes(GraphicsSettings.currentRenderPipeline))
            {
                SerializedObject pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
                pipeline.FindProperty(LightProbeSystemField).intValue = LightProbeGroupsValue;
                pipeline.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(GraphicsSettings.currentRenderPipeline);
            }

            if (!Lightmapping.TryGetLightingSettings(out LightingSettings settings))
            {
                settings = new LightingSettings { name = scene.name + " Lighting" };
                string settingsPath = AssetDatabase.GenerateUniqueAssetPath(
                    Path.Combine(Path.GetDirectoryName(scene.path), scene.name + " Lighting.lighting").Replace('\\', '/'));
                AssetDatabase.CreateAsset(settings, settingsPath);
                Lightmapping.lightingSettings = settings;
            }
            Undo.RecordObject(settings, "Set Up Baked Ambient Occlusion");
            settings.bakedGI = true;
            settings.realtimeGI = false;
            // The lightmap only holds a brightness, so direction data would be wasted memory.
            settings.directionalityMode = LightmapsMode.NonDirectional;
            // One bounce is the sky light reaching a surface. A second bounce would carry light reflected off
            // coloured surfaces and tint the occlusion.
            settings.maxBounces = 1;
            EditorUtility.SetDirty(settings);

            MakeRealtime(controller.SunLight);
            MakeRealtime(controller.MoonLight);

            foreach (MeshRenderer renderer in FindStaticRenderers(scene, ReceiveGI.LightProbes))
            {
                Undo.RecordObject(renderer, "Receive GI from Lightmaps");
                renderer.receiveGI = ReceiveGI.Lightmaps;
                EditorUtility.SetDirty(renderer);
            }

            // Terrains only get a lightmap when they contribute to Global Illumination.
            foreach (Terrain terrain in FindTerrainsWithoutGI(scene))
            {
                GameObject terrainObject = terrain.gameObject;
                Undo.RecordObject(terrainObject, "Contribute GI");
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(terrainObject);
                GameObjectUtility.SetStaticEditorFlags(terrainObject, flags | StaticEditorFlags.ContributeGI);
            }

            // The lightmapper skips a terrain whose heightmap or holes were changed on the GPU and not read
            // back ("Terrain excluded from bake ... texture is dirty"), which terrain importers can leave behind.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                {
                    TerrainData data = terrain.terrainData;
                    if (data == null)
                    {
                        continue;
                    }
                    data.SyncHeightmap();
                    data.SyncTexture(TerrainData.HolesTextureName);
                    EditorUtility.SetDirty(data);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return true;
        }

        // ---------------------------------------------------------------- Bake

        /// <summary> Sets up the scene if needed, then bakes the ambient occlusion lightmaps. </summary>
        public static void BakeAmbientOcclusion(SkyController controller)
        {
            if (IsBaking || EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            {
                return;
            }

            if (!SetUp(controller))
            {
                return;
            }

            bake = new BakeState
            {
                controller = controller,
                // Changing the URP asset rebuilds the render pipeline; give it a few frames.
                framesToWait = 5,
                ambientMode = RenderSettings.ambientMode,
                ambientLight = RenderSettings.ambientLight,
                ambientIntensity = RenderSettings.ambientIntensity,
            };
            Status = "Getting ready to bake...";
            EditorApplication.update += Tick;
        }

        public static void Cancel()
        {
            if (!IsBaking)
            {
                return;
            }
            if (Lightmapping.isRunning)
            {
                Lightmapping.Cancel();
            }
            Finish("Bake cancelled.");
        }

        private static void Tick()
        {
            if (bake == null)
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (bake.controller == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Finish("Bake stopped: the Sky Controller is gone or Play mode started.");
                return;
            }
            if (bake.framesToWait > 0)
            {
                bake.framesToWait--;
                return;
            }

            if (bake.started)
            {
                if (Lightmapping.isRunning)
                {
                    // The lightmapper reads the scene a while after it starts running, so the terrains keep the
                    // bake material until it is done. Saving and entering Play mode put theirs back first.
                    bake.seenRunning = true;
                    return;
                }
                if (!bake.seenRunning && EditorApplication.timeSinceStartup - bake.startedAt < 10.0)
                {
                    return;
                }
                Finish(LightmapSettings.lightmaps.Length > 0
                    ? "Ambient occlusion baked."
                    : "Baking finished without lightmaps. Mark the scenery Static (Contribute GI) and check the Console.");
                return;
            }

            // A plain red sky: the red channel then holds sky visibility (0 to 1). The Sky Controller is told
            // to leave it alone, or it would put its colours back on the next repaint. Night lights go green.
            SkyController.HoldAmbientLight = true;
            ApplyBakeSky();
            PrepareNightLights(bake);
            PrepareTerrains(bake);
            // The bake-only changes must never be saved: a script reload would lose track of them, and a
            // save would store the temporary terrain material as a missing one (the terrain turns pink).
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            Status = "Baking ambient occlusion...";
            if (!Lightmapping.BakeAsync())
            {
                Finish("Could not start baking. Check the Console.");
                return;
            }
            bake.started = true;
            bake.startedAt = EditorApplication.timeSinceStartup;
        }

        private static void ApplyBakeSky()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.red;
            RenderSettings.ambientIntensity = 1f;
        }

        private static void PrepareTerrains(BakeState state)
        {
            Shader terrainLit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (terrainLit == null)
            {
                return;
            }
            foreach (GameObject root in state.controller.gameObject.scene.GetRootGameObjects())
            {
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(false))
                {
                    Material material = terrain.materialTemplate;
                    // A terrain without a material renders pink no matter what; leave it alone so the bake
                    // can never be the one that stores an empty material on it.
                    if (material == null || material.GetTag("TerrainCompatible", false) == "True")
                    {
                        continue;
                    }
                    if (state.bakeTerrainMaterial == null)
                    {
                        state.bakeTerrainMaterial = new Material(terrainLit) { name = "Cozy Bake Terrain", hideFlags = HideFlags.DontSave };
                    }
                    state.terrainMaterials.Add((terrain, material));
                    RememberTerrainMaterial(terrain, material);
                    terrain.materialTemplate = state.bakeTerrainMaterial;
                }
            }
        }

        private static void PrepareNightLights(BakeState state)
        {
            foreach (GameObject root in state.controller.gameObject.scene.GetRootGameObjects())
            {
                foreach (CozyNightLight nightLight in root.GetComponentsInChildren<CozyNightLight>(false))
                {
                    if (!nightLight.TryGetComponent(out Light lamp))
                    {
                        continue;
                    }
                    state.nightLights.Add((lamp, lamp.color));
                    lamp.lightmapBakeType = LightmapBakeType.Baked;
                    lamp.color = Color.green;
                }
            }
        }

        /// <summary> Puts back the terrain materials and night light colors that the bake replaced. Safe to call twice. </summary>
        private static void RestoreBakeChanges(BakeState state)
        {
            RestoreTerrainMaterials(state);
            foreach ((Light lamp, Color color) in state.nightLights)
            {
                if (lamp != null)
                {
                    lamp.color = color;
                }
            }
            state.nightLights.Clear();
        }

        private static void RestoreTerrainMaterials(BakeState state)
        {
            foreach ((Terrain terrain, Material material) in state.terrainMaterials)
            {
                if (terrain != null)
                {
                    terrain.materialTemplate = material;
                    // A terrain in a prefab instance can get the temporary material recorded as an override while
                    // the bake runs. That override would keep pointing at it after it is destroyed, and the scene
                    // (and the copy Unity makes for Play mode) would store an empty material: pink on reload.
                    if (PrefabUtility.IsPartOfPrefabInstance(terrain))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
                    }
                }
            }
            state.terrainMaterials.Clear();
            SessionState.EraseString(TerrainMaterialsKey);
            if (state.bakeTerrainMaterial != null)
            {
                Object.DestroyImmediate(state.bakeTerrainMaterial);
                state.bakeTerrainMaterial = null;
            }
        }

        // ---------------------------------------------------------------- Terrain material safety net

        // "terrain GlobalObjectId|material GUID" lines for the terrains whose material the bake replaced.
        // SessionState outlives script reloads, so a bake cut off by one (or by Play mode) can still be undone.
        private const string TerrainMaterialsKey = "CozyShaders.BakeTerrainMaterials";

        private static void RememberTerrainMaterial(Terrain terrain, Material material)
        {
            string materialGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material));
            if (string.IsNullOrEmpty(materialGuid))
            {
                return;
            }
            string line = GlobalObjectId.GetGlobalObjectIdSlow(terrain) + "|" + materialGuid;
            string saved = SessionState.GetString(TerrainMaterialsKey, "");
            SessionState.SetString(TerrainMaterialsKey, string.IsNullOrEmpty(saved) ? line : saved + "\n" + line);
        }

        /// <summary>
        /// Gives back their own material to terrains a bake left without it (its temporary material is gone
        /// after a script reload or Play mode, which shows as pink). Runs after every script reload.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void WatchLeftoverTerrainMaterials()
        {
            EditorApplication.delayCall += RestoreLeftoverTerrainMaterials;
            EditorApplication.delayCall += RevertEmptyTerrainMaterials;
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.delayCall += RestoreLeftoverTerrainMaterials;
                    EditorApplication.delayCall += RevertEmptyTerrainMaterials;
                }
            };
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += RevertEmptyTerrainMaterials;
        }

        /// <summary>
        /// Terrains in prefab instances whose scene stored an empty material override (left by older bakes, see
        /// RestoreTerrainMaterials) while their prefab has a material: drop the override, so they use the prefab's
        /// material again instead of rendering pink.
        /// </summary>
        private static void RevertEmptyTerrainMaterials()
        {
            if (IsBaking || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded)
                {
                    continue;
                }
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                    {
                        if (terrain.materialTemplate != null || !PrefabUtility.IsPartOfPrefabInstance(terrain))
                        {
                            continue;
                        }
                        Terrain source = PrefabUtility.GetCorrespondingObjectFromSource(terrain);
                        if (source == null || source.materialTemplate == null)
                        {
                            continue;
                        }
                        SerializedProperty material = new SerializedObject(terrain).FindProperty("m_MaterialTemplate");
                        if (material == null || !material.prefabOverride)
                        {
                            continue;
                        }
                        PrefabUtility.RevertPropertyOverride(material, InteractionMode.AutomatedAction);
                        EditorSceneManager.MarkSceneDirty(scene);
                        Debug.Log($"Cozy Sky: '{terrain.name}' had lost its material; it uses its prefab's material ('{source.materialTemplate.name}') again. Save the scene to keep it.");
                    }
                }
            }
        }

        private static void RestoreLeftoverTerrainMaterials()
        {
            {
                // In Play mode the scene is a copy; fix it in the editor scene, after Play mode ends.
                if (IsBaking || EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return;
                }
                string saved = SessionState.GetString(TerrainMaterialsKey, "");
                if (string.IsNullOrEmpty(saved))
                {
                    return;
                }
                foreach (string line in saved.Split('\n'))
                {
                    string[] parts = line.Split('|');
                    if (parts.Length != 2 || !GlobalObjectId.TryParse(parts[0], out GlobalObjectId id))
                    {
                        continue;
                    }
                    Terrain terrain = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as Terrain;
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(parts[1]));
                    if (terrain == null || material == null)
                    {
                        continue;
                    }
                    Material current = terrain.materialTemplate;
                    if (current == null || current.name == "Cozy Bake Terrain")
                    {
                        terrain.materialTemplate = material;
                        EditorUtility.SetDirty(terrain);
                        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
                        Debug.Log($"Cozy Sky: gave '{terrain.name}' its material back after an interrupted bake.");
                    }
                }
                SessionState.EraseString(TerrainMaterialsKey);
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            // Runs before Unity copies the scene for Play mode.
            if (change == PlayModeStateChange.ExitingEditMode && bake != null)
            {
                RestoreBakeChanges(bake);
            }
        }

        private static void OnBeforeAssemblyReload()
        {
            Cancel();
        }

        private static void OnSceneSaving(Scene scene, string path)
        {
            // The lightmapper reads the scene when the bake starts, so restoring early does not change it.
            if (bake != null)
            {
                RestoreBakeChanges(bake);
            }
        }

        private static void Finish(string message)
        {
            EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            BakeState finished = bake;
            bake = null;
            Status = message;
            Debug.Log("Cozy Sky: " + message);

            SkyController.HoldAmbientLight = false;
            if (finished == null)
            {
                return;
            }

            RenderSettings.ambientMode = finished.ambientMode;
            RenderSettings.ambientLight = finished.ambientLight;
            RenderSettings.ambientIntensity = finished.ambientIntensity;
            RestoreBakeChanges(finished);

            if (finished.controller != null)
            {
                ReloadTreeLightProbes(finished.controller.gameObject.scene);
                // Puts the sky's ambient colours for the current time back.
                finished.controller.Apply();
                EditorSceneManager.MarkSceneDirty(finished.controller.gameObject.scene);
                EditorSceneManager.SaveScene(finished.controller.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Terrains with Bake Light Probes For Trees give every tree its own baked probe, which is where the trees
        /// read the night lights from. A terrain picks those probes up when it is enabled, so right after a bake
        /// its trees kept the old ones (no lamp light) until the next script reload. Turning each terrain off and
        /// on again makes it read the new ones at once.
        /// </summary>
        private static void ReloadTreeLightProbes(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(false))
                {
                    if (!terrain.enabled || !terrain.bakeLightProbesForTrees)
                    {
                        continue;
                    }
                    terrain.enabled = false;
                    terrain.enabled = true;
                }
            }
        }

        // ---------------------------------------------------------------- Helpers

        private static bool UsesAdaptiveProbeVolumes(RenderPipelineAsset pipeline)
        {
            if (pipeline == null)
            {
                return false;
            }
            SerializedProperty system = new SerializedObject(pipeline).FindProperty(LightProbeSystemField);
            return system != null && system.intValue != LightProbeGroupsValue;
        }

        /// <summary> Static (Contribute GI) renderers in the scene that take their Global Illumination from the given source. </summary>
        /// <summary> Baked or Mixed lights other than the sun, moon and night lights: they would bake into every channel. </summary>
        private static int CountStrayBakedLights(Scene scene, SkyController controller)
        {
            int count = 0;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return count;
            }
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Light light in root.GetComponentsInChildren<Light>(false))
                {
                    bool isSky = light == controller.SunLight || light == controller.MoonLight;
                    if (!isSky && light.enabled && light.lightmapBakeType != LightmapBakeType.Realtime && !light.TryGetComponent(out CozyNightLight _))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private static List<Terrain> FindTerrainsWithoutGI(Scene scene)
        {
            List<Terrain> terrains = new List<Terrain>();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return terrains;
            }
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                {
                    bool contributesGI = GameObjectUtility.GetStaticEditorFlags(terrain.gameObject).HasFlag(StaticEditorFlags.ContributeGI);
                    if (!contributesGI)
                    {
                        terrains.Add(terrain);
                    }
                }
            }
            return terrains;
        }

        private static List<MeshRenderer> FindStaticRenderers(Scene scene, ReceiveGI source)
        {
            List<MeshRenderer> renderers = new List<MeshRenderer>();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return renderers;
            }
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool contributesGI = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject).HasFlag(StaticEditorFlags.ContributeGI);
                    if (contributesGI && renderer.receiveGI == source)
                    {
                        renderers.Add(renderer);
                    }
                }
            }
            return renderers;
        }

        private static bool IsBaked(Light light)
        {
            return light != null && light.lightmapBakeType != LightmapBakeType.Realtime;
        }

        private static void MakeRealtime(Light light)
        {
            if (!IsBaked(light))
            {
                return;
            }
            Undo.RecordObject(light, "Make Light Realtime");
            light.lightmapBakeType = LightmapBakeType.Realtime;
            EditorUtility.SetDirty(light);
        }
    }
}
#endif
