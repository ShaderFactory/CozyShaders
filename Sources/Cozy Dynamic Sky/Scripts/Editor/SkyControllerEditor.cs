// Compiled by the package's runtime assembly, so it stays inside UNITY_EDITOR (see AGENTS.md).
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Sky Controller Inspector: a time slider to preview the day, the profile with a "New Profile"
    /// button, a warning with a "Fix" button when the scene no longer matches the controller, and the
    /// profile's own settings so the look can be tuned without leaving the sky object.
    /// </summary>
    [CustomEditor(typeof(SkyController))]
    public class SkyControllerEditor : UnityEditor.Editor
    {
        private SerializedProperty timeOfDayProperty;
        private SerializedProperty profileProperty;
        private UnityEditor.Editor profileEditor;
        private bool showProfileSettings = true;

        private void OnEnable()
        {
            timeOfDayProperty = serializedObject.FindProperty("timeOfDay");
            profileProperty = serializedObject.FindProperty("profile");
        }

        private void OnDisable()
        {
            if (profileEditor != null)
            {
                DestroyImmediate(profileEditor);
            }
        }

        public override void OnInspectorGUI()
        {
            SkyController controller = (SkyController)target;
            serializedObject.Update();

            DrawProblems(controller);
            DrawTimeOfDay();
            DrawProfileField(controller);

            EditorGUILayout.Space();
            DrawPropertiesExcluding(serializedObject, "m_Script", "timeOfDay", "profile");

            serializedObject.ApplyModifiedProperties();

            DrawCloudShadowsButton(controller);
            DrawBakedLighting(controller);
            DrawProfileSettings(controller);
        }

        public override bool RequiresConstantRepaint()
        {
            // Keep the bake progress line moving while a bake runs.
            return SkyLightingBaker.IsBaking;
        }

        // Skies made before the Cloud Shadows component existed do not have it.
        private static void DrawCloudShadowsButton(SkyController controller)
        {
            if (EditorUtility.IsPersistent(controller) || controller.GetComponent<CloudShadows>() != null)
            {
                return;
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Add Cloud Shadows"))
            {
                CozySkySetup.AddCloudShadows(controller, registerUndo: true);
            }
        }

        private void DrawBakedLighting(SkyController controller)
        {
            // Baking needs a scene; the prefab asset has none.
            if (EditorUtility.IsPersistent(controller))
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Baked Ambient Occlusion", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Bakes how much sky each spot sees into lightmaps. Cozy shaders tint it with the sky at the current time; nothing bounces.", EditorStyles.wordWrappedMiniLabel);

            List<string> setupProblems = SkyLightingBaker.FindSetupProblems(controller);
            if (setupProblems.Count > 0)
            {
                EditorGUILayout.HelpBox("Bake Ambient Occlusion will set these up first:\n" + string.Join("\n", setupProblems), MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(SkyLightingBaker.DescribeBake(), MessageType.None);
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (SkyLightingBaker.IsBaking)
                {
                    if (GUILayout.Button("Cancel Bake"))
                    {
                        SkyLightingBaker.Cancel();
                    }
                }
                else if (GUILayout.Button(new GUIContent("Bake Ambient Occlusion",
                             "Bakes sky occlusion lightmaps for static objects (Contribute GI). Bake again after moving them.")))
                {
                    SkyLightingBaker.BakeAmbientOcclusion(controller);
                }
            }

            if (!string.IsNullOrEmpty(SkyLightingBaker.Status))
            {
                EditorGUILayout.LabelField(SkyLightingBaker.Status, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawProblems(SkyController controller)
        {
            // Scene settings only exist for a controller in a scene, not for the prefab asset.
            if (EditorUtility.IsPersistent(controller))
            {
                return;
            }

            List<string> problems = CozySkySetup.FindProblems(controller);
            if (problems.Count == 0)
            {
                return;
            }

            EditorGUILayout.HelpBox(string.Join("\n", problems), MessageType.Warning);
            if (GUILayout.Button("Fix"))
            {
                CozySkySetup.FixProblems(controller);
                serializedObject.Update();
            }
            EditorGUILayout.Space();
        }

        private void DrawTimeOfDay()
        {
            float hours = timeOfDayProperty.floatValue;
            int wholeHours = Mathf.FloorToInt(hours) % 24;
            int minutes = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);

            EditorGUILayout.LabelField("Time of Day", $"{wholeHours:00}:{minutes:00}", EditorStyles.boldLabel);
            EditorGUILayout.Slider(timeOfDayProperty, 0f, SkyController.HoursPerDay, GUIContent.none);
        }

        private void DrawProfileField(SkyController controller)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(profileProperty);
            if (GUILayout.Button(new GUIContent("New Profile", "Save a copy of the current profile in Assets and use it."), GUILayout.Width(90f)))
            {
                CreateProfileCopy(controller);
            }
            EditorGUILayout.EndHorizontal();

            SkyProfile profile = profileProperty.objectReferenceValue as SkyProfile;
            if (profile != null && AssetDatabase.GetAssetPath(profile).StartsWith("Packages/"))
            {
                EditorGUILayout.HelpBox(
                    "This profile ships with the Cozy Shaders package. Click New Profile to make your own copy before changing it.",
                    MessageType.Info);
            }
        }

        private void CreateProfileCopy(SkyController controller)
        {
            SkyProfile current = profileProperty.objectReferenceValue as SkyProfile;
            string suggestedName = current != null ? current.name + " Copy" : "New Sky Profile";

            string path = EditorUtility.SaveFilePanelInProject(
                "New Sky Profile", suggestedName, "asset", "Where should the new Sky Profile be saved?");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            SkyProfile copy = current != null ? Instantiate(current) : CreateInstance<SkyProfile>();
            AssetDatabase.CreateAsset(copy, path);
            AssetDatabase.SaveAssets();

            profileProperty.objectReferenceValue = copy;
            serializedObject.ApplyModifiedProperties();
            EditorGUIUtility.PingObject(copy);
        }

        private void DrawProfileSettings(SkyController controller)
        {
            SkyProfile profile = controller.Profile;
            if (profile == null)
            {
                return;
            }

            EditorGUILayout.Space();
            showProfileSettings = EditorGUILayout.Foldout(showProfileSettings, $"Profile Settings ({profile.name})", true);
            if (!showProfileSettings)
            {
                return;
            }

            CreateCachedEditor(profile, null, ref profileEditor);
            EditorGUI.BeginChangeCheck();
            EditorGUI.indentLevel++;
            profileEditor.OnInspectorGUI();
            EditorGUI.indentLevel--;
            if (EditorGUI.EndChangeCheck())
            {
                // The controller only re-reads the profile when it updates, so refresh it now.
                controller.Apply();
                SceneView.RepaintAll();
            }
        }
    }
}
#endif
