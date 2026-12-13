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
    /// "Bake Time of Day": bakes one Adaptive Probe Volume Lighting Scenario per time of day listed on the
    /// Sky Controller, with the sun, moon and ambient light as they are at that hour. The direct sun stays
    /// realtime (Mixed lights in Baked Indirect mode); the probes only hold the bounced light and sky.
    ///
    /// Also sets up what the bake needs: Adaptive Probe Volumes on the URP asset, a global Probe Volume,
    /// Lighting Settings, Mixed sun and moon, and a Baking Set with the scenarios.
    /// </summary>
    public static class SkyLightingBaker
    {
        // Serialized field names on UniversalRenderPipelineAsset. Its setters are internal, so the
        // asset is changed the way its own Inspector does it.
        private const string LightProbeSystemField = "m_LightProbeSystem";
        private const string ScenariosField = "m_SupportProbeVolumeScenarios";
        private const string ScenarioBlendingField = "m_SupportProbeVolumeScenarioBlending";
        private const int AdaptiveProbeVolumesValue = 1;
        private const int LightProbeGroupsValue = 0;

        // Bake progress, shown by the Sky Controller Inspector.
        public static bool IsBaking => bake != null;
        public static string Status { get; private set; } = "";

        private class BakeState
        {
            public SkyController controller;
            public ProbeVolumeBakingSet bakingSet;
            public List<BakedLightingTime> times;
            public int index = -1;
            public bool waitingForBake;
            public int framesToWait;
            public int initializeAttempts;
            public float originalTime;
        }

        private static BakeState bake;

        // ---------------------------------------------------------------- Quality levels (per platform)

        /// <summary> Whether a URP asset uses Adaptive Probe Volumes with scenario blending. </summary>
        public static bool UsesBakedLighting(RenderPipelineAsset pipeline)
        {
            if (pipeline == null)
            {
                return false;
            }
            SerializedObject serialized = new SerializedObject(pipeline);
            SerializedProperty system = serialized.FindProperty(LightProbeSystemField);
            SerializedProperty blending = serialized.FindProperty(ScenarioBlendingField);
            return system != null && system.intValue == AdaptiveProbeVolumesValue
                   && blending != null && blending.boolValue;
        }

        /// <summary>
        /// Turns Adaptive Probe Volumes with Lighting Scenario blending on or off for a URP asset. Quality
        /// levels with it off (for example a Mobile level) fall back to the Sky Profile's ambient light.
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
            if (enabled)
            {
                serialized.FindProperty(ScenariosField).boolValue = true;
                serialized.FindProperty(ScenarioBlendingField).boolValue = true;
            }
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

            if (!UsesBakedLighting(GraphicsSettings.currentRenderPipeline))
            {
                problems.Add($"The current quality level ({QualitySettings.names[QualitySettings.GetQualityLevel()]}) does not use Adaptive Probe Volumes with scenario blending.");
            }

            if (FindGlobalProbeVolume(controller.gameObject.scene) == null)
            {
                problems.Add("The scene has no global Adaptive Probe Volume.");
            }

            if (!Lightmapping.TryGetLightingSettings(out LightingSettings settings))
            {
                problems.Add("The scene has no Lighting Settings asset.");
            }
            else if (!settings.bakedGI || settings.mixedBakeMode != MixedLightingMode.IndirectOnly)
            {
                problems.Add("Lighting Settings need Baked Global Illumination on and Mixed Lighting Mode \"Baked Indirect\".");
            }

            int lightmapped = FindLightmapReceivers(controller.gameObject.scene).Count;
            if (lightmapped > 0)
            {
                problems.Add($"{lightmapped} static renderer(s) receive Global Illumination from lightmaps, so they ignore the probes. They should use Light Probes.");
            }

            if (!IsMixed(controller.SunLight) || !IsMixed(controller.MoonLight))
            {
                problems.Add("The sun and moon lights should be Mixed, so their bounced light is baked while their direct light stays realtime.");
            }

            ProbeVolumeBakingSet bakingSet = FindBakingSet(controller.gameObject.scene);
            if (bakingSet == null)
            {
                problems.Add("The scene has no Baking Set yet.");
            }
            else
            {
                foreach (BakedLightingTime time in controller.BakedLightingTimes)
                {
                    if (!ContainsScenario(bakingSet, time.scenario))
                    {
                        problems.Add($"The Baking Set has no \"{time.scenario}\" Lighting Scenario.");
                    }
                }
            }

            return problems;
        }

        /// <summary> Which of the controller's scenarios already have baked data. </summary>
        public static string DescribeBakedScenarios(SkyController controller)
        {
            ProbeVolumeBakingSet bakingSet = FindBakingSet(controller.gameObject.scene);
            if (bakingSet == null)
            {
                return "Not baked yet.";
            }

            List<string> lines = new List<string>();
            foreach (BakedLightingTime time in controller.BakedLightingTimes)
            {
                bool baked = ContainsScenario(bakingSet, time.scenario) && bakingSet.HasBakedData(time.scenario);
                lines.Add($"{time.scenario} ({FormatHour(time.hour)}): {(baked ? "baked" : "not baked")}");
            }
            return string.Join("\n", lines);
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
                    Status = "Save the scene first: baked lighting is stored next to it.";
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
            Undo.RecordObject(settings, "Set Up Baked Lighting");
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            EditorUtility.SetDirty(settings);

            MakeMixed(controller.SunLight);
            MakeMixed(controller.MoonLight);

            // Static renderers default to lightmaps, which bake one time of day and ignore the probes.
            // With Light Probes they read the Adaptive Probe Volume, so the blended scenarios reach them.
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
            SetScenarios(bakingSet, controller.BakedLightingTimes);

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
            AssetDatabase.CreateAsset(bakingSet, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + scene.name + " Baking Set.asset"));

            bakingSet.TryAddScene(AssetDatabase.AssetPathToGUID(scene.path));
            EditorUtility.SetDirty(bakingSet);
            AssetDatabase.SaveAssets();
            return bakingSet;
        }

        /// <summary> Makes the Baking Set's scenarios exactly the controller's, keeping data already baked. </summary>
        private static void SetScenarios(ProbeVolumeBakingSet bakingSet, IReadOnlyList<BakedLightingTime> times)
        {
            foreach (BakedLightingTime time in times)
            {
                if (!string.IsNullOrEmpty(time.scenario))
                {
                    bakingSet.TryAddScenario(time.scenario);
                }
            }

            // Drop Unity's "Default" scenario when the controller does not use it, so it is not baked for nothing.
            bool usesDefault = false;
            foreach (BakedLightingTime time in times)
            {
                usesDefault |= time.scenario == "Default";
            }
            if (!usesDefault && ContainsScenario(bakingSet, "Default") && bakingSet.lightingScenarios.Count > 1)
            {
                SetActiveScenario(bakingSet, times[0].scenario);
                bakingSet.RemoveScenario("Default");
            }

            EditorUtility.SetDirty(bakingSet);
        }

        // ---------------------------------------------------------------- Bake

        /// <summary> Sets up the scene if needed, then bakes every scenario one after the other. </summary>
        public static void BakeTimeOfDay(SkyController controller)
        {
            if (IsBaking || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (controller.BakedLightingTimes.Count == 0)
            {
                Status = "Add at least one time of day to bake.";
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
                times = new List<BakedLightingTime>(controller.BakedLightingTimes),
                originalTime = controller.TimeOfDay,
                // Turning on Adaptive Probe Volumes rebuilds the render pipeline; give it a few frames.
                framesToWait = 5,
            };
            SkyController.PauseBakedLightingBlend = true;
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

            // Saving assets or changing the URP asset restarts the render pipeline, which shuts Adaptive
            // Probe Volumes down until something renders again. Render once so the bake can start.
            if (!ProbeReferenceVolume.instance.isInitialized)
            {
                RenderOnce();
                if (!ProbeReferenceVolume.instance.isInitialized)
                {
                    if (++bake.initializeAttempts > 30)
                    {
                        Finish("Adaptive Probe Volumes did not start. Check that the current quality level's URP asset uses them.");
                    }
                    return;
                }
            }

            if (bake.waitingForBake)
            {
                if (AdaptiveProbeVolumes.isRunning || Lightmapping.isRunning)
                {
                    return;
                }
                bake.waitingForBake = false;
                if (!bake.bakingSet.HasBakedData(bake.times[bake.index].scenario))
                {
                    Finish($"Baking \"{bake.times[bake.index].scenario}\" failed. Check the Console.");
                    return;
                }
            }

            bake.index++;
            if (bake.index >= bake.times.Count)
            {
                Finish($"Baked {bake.times.Count} times of day.");
                return;
            }

            BakedLightingTime time = bake.times[bake.index];
            if (string.IsNullOrEmpty(time.scenario))
            {
                return;
            }

            // Light the scene as it is at this hour, make the scenario active, and bake it.
            SetActiveScenario(bake.bakingSet, time.scenario);
            bake.controller.SetTime(time.hour);
            Status = $"Baking \"{time.scenario}\" ({FormatHour(time.hour)}), {bake.index + 1} of {bake.times.Count}...";

            if (!AdaptiveProbeVolumes.BakeAsync())
            {
                Finish($"Could not start baking \"{time.scenario}\". Check the Console, and that the scene has renderers with Contribute Global Illumination on.");
                return;
            }
            bake.waitingForBake = true;
        }

        private static void Finish(string message)
        {
            EditorApplication.update -= Tick;
            BakeState finished = bake;
            bake = null;
            SkyController.PauseBakedLightingBlend = false;
            Status = message;
            Debug.Log("Cozy Sky: " + message);

            if (finished != null && finished.controller != null)
            {
                finished.controller.SetTime(finished.originalTime);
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

        /// <summary>
        /// Makes a scenario the one the next bake writes to. Set through the asset's serialized data, because
        /// Unity's own setter refuses scenarios that have not been baked yet.
        /// </summary>
        private static void SetActiveScenario(ProbeVolumeBakingSet bakingSet, string scenario)
        {
            SerializedObject serialized = new SerializedObject(bakingSet);
            serialized.FindProperty("lightingScenario").stringValue = scenario;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool ContainsScenario(ProbeVolumeBakingSet bakingSet, string scenario)
        {
            foreach (string existing in bakingSet.lightingScenarios)
            {
                if (existing == scenario)
                {
                    return true;
                }
            }
            return false;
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

        private static bool IsMixed(Light light)
        {
            return light != null && light.lightmapBakeType == LightmapBakeType.Mixed;
        }

        private static void MakeMixed(Light light)
        {
            if (light == null || light.lightmapBakeType == LightmapBakeType.Mixed)
            {
                return;
            }
            Undo.RecordObject(light, "Make Light Mixed");
            light.lightmapBakeType = LightmapBakeType.Mixed;
            EditorUtility.SetDirty(light);
        }

        public static string FormatHour(float hours)
        {
            int wholeHours = Mathf.FloorToInt(hours) % 24;
            int minutes = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);
            return $"{wholeHours:00}:{minutes:00}";
        }
    }
}
#endif
