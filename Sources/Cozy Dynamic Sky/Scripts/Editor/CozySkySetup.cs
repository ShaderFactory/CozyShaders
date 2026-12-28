// Compiled by the package's runtime assembly, so it stays inside UNITY_EDITOR (see AGENTS.md).
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Puts a Cozy Sky in the scene (GameObject > Cozy Shaders > Cozy Sky) and checks that a
    /// Sky Controller and the scene's Lighting settings still agree.
    /// </summary>
    public static class CozySkySetup
    {
        // Assets are found by GUID so the setup works wherever the package is installed.
        private const string DefaultProfileGuid = "a3c4f1e2b7d94f0e9c1a6b5d8e2f7c30";
        private const string SkyMaterialGuid = "b6e33927a56d9f34584cb76c8f9f9bb1";

        public const string RootName = "Cozy Sky";

        private static readonly Color SunLightColor = new Color(1f, 0.96f, 0.88f);

        public static SkyProfile LoadDefaultProfile()
        {
            return AssetDatabase.LoadAssetAtPath<SkyProfile>(AssetDatabase.GUIDToAssetPath(DefaultProfileGuid));
        }

        public static Material LoadSkyMaterial()
        {
            return AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(SkyMaterialGuid));
        }

        [MenuItem("GameObject/Cozy Shaders/Cozy Sky", false, 10)]
        private static void CreateFromMenu(MenuCommand command)
        {
            CreateSkyAskingUser(command.context as GameObject);
        }

        /// <summary>
        /// Creates the Cozy Sky the way the GameObject menu does: if the scene already has one it is
        /// selected instead, and an existing directional light can be reused or replaced. Returns the
        /// new controller, or null when the user cancels or the scene already had a sky.
        /// </summary>
        public static SkyController CreateSkyAskingUser(GameObject parent)
        {
            SkyController existing = Object.FindAnyObjectByType<SkyController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                EditorUtility.DisplayDialog(RootName, $"This scene already has a Cozy Sky on \"{existing.name}\".", "OK");
                Selection.activeObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing.gameObject);
                return null;
            }

            Light reuseAsSun = null;
            Light existingLight = FindDirectionalLight();
            if (existingLight != null)
            {
                int choice = EditorUtility.DisplayDialogComplex(
                    RootName,
                    $"The scene already has a directional light, \"{existingLight.name}\".\n\n" +
                    "Reuse it as the sun, or turn it off and add a new sun?",
                    "Reuse as Sun",
                    "Cancel",
                    "Replace");

                if (choice == 1)
                {
                    return null;
                }

                if (choice == 0)
                {
                    reuseAsSun = existingLight;
                }
                else
                {
                    // Replace: keep the old light in the scene but turned off, so nothing is lost.
                    Undo.RecordObject(existingLight.gameObject, "Turn Off Old Sun");
                    existingLight.gameObject.SetActive(false);
                }
            }

            SkyController controller = CreateSky(reuseAsSun);
            GameObjectUtility.SetParentAndAlign(controller.gameObject, parent);
            Selection.activeObject = controller.gameObject;
            return controller;
        }

        /// <summary>
        /// Creates the Cozy Sky object (controller, sun and moon), wires it to the default profile and
        /// sky material, and sets the scene's skybox and fog. Pass a light to reuse it as the sun.
        /// </summary>
        public static SkyController CreateSky(Light reuseAsSun)
        {
            SkyController controller = BuildSkyObject(reuseAsSun, registerUndo: true);
            ApplySceneSettings(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            return controller;
        }

        /// <summary>
        /// Builds the Cozy Sky hierarchy without touching scene settings. The prefab is made from this too.
        /// </summary>
        public static SkyController BuildSkyObject(Light reuseAsSun, bool registerUndo)
        {
            GameObject root = new GameObject(RootName);
            if (registerUndo)
            {
                Undo.RegisterCreatedObjectUndo(root, "Create Cozy Sky");
            }

            Light sun;
            if (reuseAsSun != null)
            {
                sun = reuseAsSun;
                if (registerUndo)
                {
                    Undo.SetTransformParent(sun.transform, root.transform, "Reuse Light as Sun");
                    Undo.RecordObject(sun.gameObject, "Reuse Light as Sun");
                }
                else
                {
                    sun.transform.SetParent(root.transform, false);
                }
                sun.gameObject.name = "Sun";
            }
            else
            {
                sun = CreateDirectionalLight("Sun", root.transform, SunLightColor, registerUndo);
            }

            Light moon = CreateDirectionalLight("Moon", root.transform, SkyProfileDefaults.MoonColor, registerUndo);

            SkyController controller = registerUndo ? Undo.AddComponent<SkyController>(root) : root.AddComponent<SkyController>();
            controller.Configure(sun, moon, LoadSkyMaterial(), LoadDefaultProfile());
            AddCloudShadows(controller, registerUndo);
            return controller;
        }

        /// <summary> Turns on the shadows of the clouds. New skies have them; older ones get them from the Inspector button. </summary>
        public static void AddCloudShadows(SkyController controller, bool registerUndo)
        {
            if (registerUndo)
            {
                Undo.AddComponent<CloudShadows>(controller.gameObject);
            }
            else
            {
                controller.gameObject.AddComponent<CloudShadows>();
            }
        }

        private static Light CreateDirectionalLight(string name, Transform parent, Color color, bool registerUndo)
        {
            GameObject lightObject = new GameObject(name);
            if (registerUndo)
            {
                Undo.RegisterCreatedObjectUndo(lightObject, "Create " + name);
            }
            lightObject.transform.SetParent(parent, false);

            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.shadows = LightShadows.Soft;
            return light;
        }

        private static Light FindDirectionalLight()
        {
            // Walk the open scenes instead of Object.FindObjectsByType, whose overloads changed between
            // Unity 6.3 and 6.6 (the 6.3 one is obsolete in 6.6).
            for (int sceneIndex = 0; sceneIndex < UnityEngine.SceneManagement.SceneManager.sceneCount; sceneIndex++)
            {
                UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(sceneIndex);
                if (!scene.isLoaded)
                {
                    continue;
                }

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Light light in root.GetComponentsInChildren<Light>())
                    {
                        if (light.type == LightType.Directional && light.GetComponentInParent<SkyController>() == null)
                        {
                            return light;
                        }
                    }
                }
            }
            return null;
        }

        /// <summary> Problems between a controller and the scene, in words an artist can act on. </summary>
        public static List<string> FindProblems(SkyController controller)
        {
            List<string> problems = new List<string>();

            if (controller.Profile == null)
            {
                problems.Add("No Sky Profile is assigned, so the sky has no colors.");
            }

            if (controller.SkyMaterial == null)
            {
                problems.Add("No sky material is assigned.");
            }
            else if (controller.SkyMaterial.shader == null || controller.SkyMaterial.shader.name != SkyController.SkyShaderName)
            {
                problems.Add($"The sky material does not use the \"{SkyController.SkyShaderName}\" shader.");
            }
            else if (RenderSettings.skybox != controller.SkyMaterial)
            {
                problems.Add("The skybox in Lighting > Environment is not this controller's sky material.");
            }

            if (controller.SunLight == null)
            {
                problems.Add("No sun light is assigned.");
            }

            if (controller.DrivesFog && !RenderSettings.fog)
            {
                problems.Add("Fog is turned off in Lighting > Environment, so the profile's fog does not show.");
            }

            return problems;
        }

        /// <summary> Fixes what <see cref="FindProblems"/> reports, using the package defaults. </summary>
        public static void FixProblems(SkyController controller)
        {
            Undo.RecordObject(controller, "Fix Cozy Sky");

            Light sun = controller.SunLight;
            Light moon = controller.MoonLight;
            if (sun == null)
            {
                sun = CreateDirectionalLight("Sun", controller.transform, SunLightColor, registerUndo: true);
            }
            if (moon == null)
            {
                moon = CreateDirectionalLight("Moon", controller.transform, SkyProfileDefaults.MoonColor, registerUndo: true);
            }

            Material sky = controller.SkyMaterial;
            if (sky == null || sky.shader == null || sky.shader.name != SkyController.SkyShaderName)
            {
                sky = LoadSkyMaterial();
            }

            SkyProfile profile = controller.Profile != null ? controller.Profile : LoadDefaultProfile();

            controller.Configure(sun, moon, sky, profile);
            ApplySceneSettings(controller);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        }

        /// <summary> Puts the sky material in Lighting > Environment and turns fog on. </summary>
        private static void ApplySceneSettings(SkyController controller)
        {
            if (controller.SkyMaterial != null)
            {
                RenderSettings.skybox = controller.SkyMaterial;
            }

            if (controller.DrivesFog)
            {
                RenderSettings.fog = true;
                // The profile sets a fog density, which Linear fog ignores.
                if (RenderSettings.fogMode == FogMode.Linear)
                {
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                }
            }

            if (controller.SunLight != null)
            {
                RenderSettings.sun = controller.SunLight;
            }

            controller.Apply();
        }
    }
}
#endif
