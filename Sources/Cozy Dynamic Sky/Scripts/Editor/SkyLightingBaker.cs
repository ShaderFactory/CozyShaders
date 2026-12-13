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
            public int framesToWait;

            // Render settings the bake replaces with a white sky, put back afterwards.
            public AmbientMode ambientMode;
            public Color ambientLight;
            public float ambientIntensity;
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
                    return;
                }
                Finish(LightmapSettings.lightmaps.Length > 0
                    ? "Ambient occlusion baked."
                    : "Baking finished without lightmaps. Mark the scenery Static (Contribute GI) and check the Console.");
                return;
            }

            // A plain white sky: the lightmap then holds sky visibility (0 to 1) and no colour. The Sky
            // Controller is told to leave it alone, or it would put its colours back on the next repaint.
            SkyController.HoldAmbientLight = true;
            ApplyWhiteSky();
            Status = "Baking ambient occlusion...";
            if (!Lightmapping.BakeAsync())
            {
                Finish("Could not start baking. Check the Console.");
                return;
            }
            bake.started = true;
        }

        private static void ApplyWhiteSky()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;
            RenderSettings.ambientIntensity = 1f;
        }

        private static void Finish(string message)
        {
            EditorApplication.update -= Tick;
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

            if (finished.controller != null)
            {
                // Puts the sky's ambient colours for the current time back.
                finished.controller.Apply();
                EditorSceneManager.MarkSceneDirty(finished.controller.gameObject.scene);
                EditorSceneManager.SaveScene(finished.controller.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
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
