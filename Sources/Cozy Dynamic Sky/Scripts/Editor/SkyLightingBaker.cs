#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// "Bake Ambient Occlusion": bakes only how much of the sky each point in the scene can see, with the
    /// Sky Occlusion feature of Adaptive Probe Volumes. At runtime URP multiplies that by the live ambient
    /// light the Sky Controller sets, so corners, tunnels and the space under roofs get darker while their
    /// colour still follows the time of day. Nothing bounces: the sun and moon stay Realtime lights and are
    /// not baked.
    ///
    /// Also sets up what the bake needs: Adaptive Probe Volumes on the URP asset, a global Probe Volume,
    /// Lighting Settings, and a Baking Set with Sky Occlusion on.
    /// </summary>
    public static class SkyLightingBaker
    {
        // Serialized field on UniversalRenderPipelineAsset. Its setter is internal, so the asset is changed
        // the way its own Inspector does it.
        private const string LightProbeSystemField = "m_LightProbeSystem";
        private const int AdaptiveProbeVolumesValue = 1;
        private const int LightProbeGroupsValue = 0;

        // Serialized fields on ProbeVolumeBakingSet that have no public setter.
        private const string SkyOcclusionField = "skyOcclusion";
        private const string DilationField = "settings.dilationSettings.enableDilation";
        private const string ProbeSpacingField = "minDistanceBetweenProbes";
        private const string ActiveScenarioField = "lightingScenario";
        private const string DefaultScenario = "Default";

        // Probes every half metre: fine enough for occlusion under roofs and between walls, without the
        // memory cost of Unity's finest settings. Only used for a new Baking Set; change it in the Lighting window.
        private const float NewBakingSetProbeSpacing = 0.5f;

        // Bake progress, shown by the Sky Controller Inspector.
        public static bool IsBaking => bake != null;
        public static string Status { get; private set; } = "";

        private class BakeState
        {
            public SkyController controller;
            public ProbeVolumeBakingSet bakingSet;
            public bool started;
            public int attempts;
            public double startAfter;
            public int framesToWait;
            public int initializeAttempts;
        }

        private static BakeState bake;

        // ---------------------------------------------------------------- Quality levels (per platform)

        /// <summary> Whether a URP asset uses Adaptive Probe Volumes, which the baked occlusion needs. </summary>
        public static bool UsesBakedLighting(RenderPipelineAsset pipeline)
        {
            if (pipeline == null)
            {
                return false;
            }
            SerializedProperty system = new SerializedObject(pipeline).FindProperty(LightProbeSystemField);
            return system != null && system.intValue == AdaptiveProbeVolumesValue;
        }

        /// <summary>
        /// Turns Adaptive Probe Volumes on or off for a URP asset. Quality levels with it off (for example a
        /// Mobile level) keep the Sky Profile's ambient light without the baked occlusion.
        /// </summary>
        public static void SetUsesBakedLighting(RenderPipelineAsset pipeline, bool enabled)
        {
            SerializedObject serialized = new SerializedObject(pipeline);
            SerializedProperty system = serialized.FindProperty(LightProbeSystemField);
            if (system == null)
            {
                Debug.LogWarning($"Cozy Sky: \"{pipeline.name}\" is not a URP asset with Adaptive Probe Volumes.", pipeline);
                return;
            }

            system.intValue = enabled ? AdaptiveProbeVolumesValue : LightProbeGroupsValue;
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(pipeline);
        }

        /// <summary> The URP asset each quality level renders with. </summary>
        public static RenderPipelineAsset GetQualityLevelPipeline(int level)
        {
            RenderPipelineAsset pipeline = QualitySettings.GetRenderPipelineAssetAt(level);
            return pipeline != null ? pipeline : GraphicsSettings.defaultRenderPipeline;
        }

        // ---------------------------------------------------------------- Checks

        /// <summary> What still has to be set up before baking, in words an artist can act on. </summary>
        public static List<string> FindSetupProblems(SkyController controller)
        {
            List<string> problems = new List<string>();
            Scene scene = controller.gameObject.scene;

            if (!UsesBakedLighting(GraphicsSettings.currentRenderPipeline))
            {
                problems.Add($"The current quality level ({QualitySettings.names[QualitySettings.GetQualityLevel()]}) does not use Adaptive Probe Volumes.");
            }

            if (FindGlobalProbeVolume(scene) == null)
            {
                problems.Add("The scene has no global Adaptive Probe Volume.");
            }

            if (!Lightmapping.TryGetLightingSettings(out LightingSettings settings))
            {
                problems.Add("The scene has no Lighting Settings asset.");
            }
            else if (!settings.bakedGI || settings.lightmapper == LightingSettings.Lightmapper.ProgressiveCPU)
            {
                problems.Add("Lighting Settings need Baked Global Illumination on and the Progressive GPU lightmapper (the CPU one cannot bake sky occlusion).");
            }

            int lightmapped = FindLightmapReceivers(scene).Count;
            if (lightmapped > 0)
            {
                problems.Add($"{lightmapped} static renderer(s) receive Global Illumination from lightmaps, so they ignore the probes. They should use Light Probes.");
            }

            if (IsBaked(controller.SunLight) || IsBaked(controller.MoonLight))
            {
                problems.Add("The sun and moon should be Realtime lights, so nothing of them gets baked.");
            }

            ProbeVolumeBakingSet bakingSet = FindBakingSet(scene);
            if (bakingSet == null)
            {
                problems.Add("The scene has no Baking Set yet.");
            }
            else if (!bakingSet.skyOcclusion)
            {
                problems.Add("The Baking Set does not bake Sky Occlusion.");
            }

            return problems;
        }

        /// <summary> One line about the current bake, for the Inspector. </summary>
        public static string DescribeBake(SkyController controller)
        {
            ProbeVolumeBakingSet bakingSet = FindBakingSet(controller.gameObject.scene);
            if (bakingSet == null || !bakingSet.HasBakedData(DefaultScenario))
            {
                return "Ambient occlusion is not baked yet.";
            }
            return "Ambient occlusion is baked. Bake again after moving static objects.";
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
                    Status = "Save the scene first: the baked occlusion is stored next to it.";
                    return false;
                }
            }

            if (!UsesBakedLighting(GraphicsSettings.currentRenderPipeline))
            {
                SetUsesBakedLighting(GraphicsSettings.currentRenderPipeline, true);
            }

            if (FindGlobalProbeVolume(scene) == null)
            {
                GameObject volumeObject = new GameObject("Adaptive Probe Volume");
                Undo.RegisterCreatedObjectUndo(volumeObject, "Add Adaptive Probe Volume");
                SceneManager.MoveGameObjectToScene(volumeObject, scene);
                ProbeVolume volume = volumeObject.AddComponent<ProbeVolume>();
                volume.mode = ProbeVolume.Mode.Global;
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
            if (settings.lightmapper == LightingSettings.Lightmapper.ProgressiveCPU)
            {
                settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            }
            EditorUtility.SetDirty(settings);

            MakeRealtime(controller.SunLight);
            MakeRealtime(controller.MoonLight);

            // Static renderers default to lightmaps, which ignore the probes. With Light Probes they read
            // the Adaptive Probe Volume, and so the baked occlusion.
            foreach (MeshRenderer renderer in FindLightmapReceivers(scene))
            {
                Undo.RecordObject(renderer, "Receive GI from Light Probes");
                renderer.receiveGI = ReceiveGI.LightProbes;
                EditorUtility.SetDirty(renderer);
            }

            ProbeVolumeBakingSet bakingSet = FindBakingSet(scene);
            if (bakingSet == null)
            {
                bakingSet = CreateBakingSet(scene);
                if (bakingSet == null)
                {
                    Status = "Could not create a Baking Set. Open Window > Rendering > Lighting > Adaptive Probe Volumes and bake once, then try again.";
                    return false;
                }
            }
            ConfigureBakingSet(bakingSet);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return true;
        }

        private static ProbeVolumeBakingSet CreateBakingSet(Scene scene)
        {
            ProbeVolumeBakingSet bakingSet = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>();

            // A new Baking Set needs its default settings, which Unity only sets through an internal method
            // (the Lighting window calls it). Without them probe placement fails.
            MethodInfo setDefaults = typeof(ProbeVolumeBakingSet).GetMethod("SetDefaults", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (setDefaults == null)
            {
                Object.DestroyImmediate(bakingSet);
                return null;
            }
            setDefaults.Invoke(bakingSet, null);

            // Same place and name as the Lighting window uses: a folder named after the scene, next to it.
            string folder = Path.Combine(Path.GetDirectoryName(scene.path), scene.name).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(scene.path).Replace('\\', '/'), scene.name);
            }
            // Changed before the asset is saved: editing it on disk while a bake runs makes Unity reload it mid-bake.
            SerializedObject serialized = new SerializedObject(bakingSet);
            SerializedProperty spacing = serialized.FindProperty(ProbeSpacingField);
            if (spacing != null)
            {
                spacing.floatValue = NewBakingSetProbeSpacing;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ConfigureBakingSet(bakingSet);

            AssetDatabase.CreateAsset(bakingSet, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + scene.name + " Baking Set.asset"));

            bakingSet.TryAddScene(AssetDatabase.AssetPathToGUID(scene.path));
            EditorUtility.SetDirty(bakingSet);
            AssetDatabase.SaveAssets();
            return bakingSet;
        }

        /// <summary>
        /// Sky Occlusion on, dilation on (so probes that end up inside walls borrow from their neighbours
        /// instead of going black), and one Lighting Scenario: the occlusion does not change with the time.
        /// </summary>
        private static void ConfigureBakingSet(ProbeVolumeBakingSet bakingSet)
        {
            bakingSet.TryAddScenario(DefaultScenario);

            SerializedObject serialized = new SerializedObject(bakingSet);
            serialized.FindProperty(SkyOcclusionField).boolValue = true;
            SerializedProperty dilation = serialized.FindProperty(DilationField);
            if (dilation != null)
            {
                dilation.boolValue = true;
            }
            // Set through the serialized data, because Unity's own setter refuses a scenario that is not baked yet.
            serialized.FindProperty(ActiveScenarioField).stringValue = DefaultScenario;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Scenarios left over from other setups would only take memory.
            List<string> extraScenarios = new List<string>();
            foreach (string scenario in bakingSet.lightingScenarios)
            {
                if (scenario != DefaultScenario)
                {
                    extraScenarios.Add(scenario);
                }
            }
            foreach (string scenario in extraScenarios)
            {
                bakingSet.RemoveScenario(scenario);
            }

            EditorUtility.SetDirty(bakingSet);
        }

        // ---------------------------------------------------------------- Bake

        /// <summary> Sets up the scene if needed, then bakes the ambient occlusion. </summary>
        public static void BakeAmbientOcclusion(SkyController controller)
        {
            if (IsBaking || EditorApplication.isPlayingOrWillChangePlaymode)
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
                bakingSet = FindBakingSet(controller.gameObject.scene),
                // Turning on Adaptive Probe Volumes rebuilds the render pipeline, sometimes a little later.
                // A bake that is running when that happens loses its data, so let it settle first.
                framesToWait = 5,
                startAfter = EditorApplication.timeSinceStartup + 1.0,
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
            if (AdaptiveProbeVolumes.isRunning)
            {
                AdaptiveProbeVolumes.Cancel();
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
                if (AdaptiveProbeVolumes.isRunning || Lightmapping.isRunning)
                {
                    return;
                }
                if (bake.bakingSet.HasBakedData(DefaultScenario))
                {
                    Finish("Ambient occlusion baked.");
                    return;
                }
                // The render pipeline restarted during the bake. Try once more.
                if (bake.attempts >= 2)
                {
                    Finish("Baking failed. Check the Console.");
                    return;
                }
                bake.started = false;
                bake.startAfter = EditorApplication.timeSinceStartup + 1.0;
                return;
            }

            if (EditorApplication.timeSinceStartup < bake.startAfter)
            {
                return;
            }

            // Saving assets or changing the URP asset restarts the render pipeline, which shuts Adaptive
            // Probe Volumes down until something renders again. Render once so the bake can start.
            ProbeReferenceVolume probes = ProbeReferenceVolume.instance;
            if (!probes.isInitialized)
            {
                RenderOnce();
                if (!probes.isInitialized)
                {
                    if (++bake.initializeAttempts > 60)
                    {
                        Finish("Adaptive Probe Volumes did not start. Check that the current quality level's URP asset uses them.");
                    }
                    return;
                }
            }

            Status = "Baking ambient occlusion...";
            if (!AdaptiveProbeVolumes.BakeAsync())
            {
                Finish("Could not start baking. Check the Console, and that the scene has renderers with Contribute Global Illumination on.");
                return;
            }
            bake.started = true;
            bake.attempts++;
        }

        private static void Finish(string message)
        {
            EditorApplication.update -= Tick;
            BakeState finished = bake;
            bake = null;
            Status = message;
            Debug.Log("Cozy Sky: " + message);

            if (finished != null && finished.controller != null)
            {
                EditorSceneManager.MarkSceneDirty(finished.controller.gameObject.scene);
                EditorSceneManager.SaveScene(finished.controller.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- Helpers

        /// <summary> The Baking Set that holds a scene, if any. </summary>
        public static ProbeVolumeBakingSet FindBakingSet(Scene scene)
        {
            string sceneGuid = AssetDatabase.AssetPathToGUID(scene.path);
            if (string.IsNullOrEmpty(sceneGuid))
            {
                return null;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:ProbeVolumeBakingSet"))
            {
                ProbeVolumeBakingSet bakingSet = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(AssetDatabase.GUIDToAssetPath(guid));
                if (bakingSet == null)
                {
                    continue;
                }
                foreach (string bakedScene in bakingSet.sceneGUIDs)
                {
                    if (bakedScene == sceneGuid)
                    {
                        return bakingSet;
                    }
                }
            }
            return null;
        }

        private static ProbeVolume FindGlobalProbeVolume(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return null;
            }
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ProbeVolume volume in root.GetComponentsInChildren<ProbeVolume>(true))
                {
                    if (volume.mode == ProbeVolume.Mode.Global)
                    {
                        return volume;
                    }
                }
            }
            return null;
        }

        /// <summary> Renders a hidden camera once, which makes the render pipeline start Adaptive Probe Volumes. </summary>
        private static void RenderOnce()
        {
            GameObject cameraObject = new GameObject("Cozy Sky Bake Camera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture target = new RenderTexture(16, 16, 24) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        /// <summary> Static renderers in the scene that take their Global Illumination from lightmaps. </summary>
        private static List<MeshRenderer> FindLightmapReceivers(Scene scene)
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
                    if (contributesGI && renderer.receiveGI == ReceiveGI.Lightmaps)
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
