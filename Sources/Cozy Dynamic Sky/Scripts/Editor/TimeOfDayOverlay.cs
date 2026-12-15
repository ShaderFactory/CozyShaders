// Compiled by the package's runtime assembly, so it stays inside UNITY_EDITOR (see AGENTS.md).
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Scene view overlay with a time of day slider, next to the built-in ones such as Cameras.
    /// It drives the first Sky Controller in the open scenes, so the day can be previewed without
    /// selecting the sky object. Below it, the baked ambient occlusion: its darkness and the Bake
    /// button (the same as in the Sky Controller Inspector). Show or hide it from the Scene view's
    /// Overlays menu (the ` key).
    /// </summary>
    [Overlay(typeof(SceneView), OverlayId, "Cozy Time of Day", true)]
    [Icon("Light Icon")]
    public class TimeOfDayOverlay : Overlay
    {
        private const string OverlayId = "cozy-shaders-time-of-day";
        private const float HoursPerDay = 24f;

        private SkyController controller;
        private SerializedObject serializedController;
        private Slider slider;
        private Label timeLabel;
        private Button createSkyButton;
        private VisualElement occlusionSection;
        private Slider darknessSlider;
        private Label darknessLabel;
        private Button bakeButton;
        private Label bakeStatus;

        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement();
            root.style.minWidth = 220f;

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;

            slider = new Slider(0f, HoursPerDay);
            slider.style.flexGrow = 1f;
            slider.RegisterValueChangedCallback(changeEvent => SetTime(changeEvent.newValue));
            row.Add(slider);

            timeLabel = new Label("--:--");
            timeLabel.style.minWidth = 40f;
            timeLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(timeLabel);

            root.Add(row);

            // Without a sky in the scene the slider has nothing to drive, so offer the same setup as
            // GameObject > Cozy Shaders > Cozy Sky.
            createSkyButton = new Button(CreateSky) { text = "Create Cozy Sky" };
            root.Add(createSkyButton);

            root.Add(CreateOcclusionSection());

            // The time also changes from the Inspector and, in Play mode, on its own, so the slider
            // follows the controller instead of only writing to it.
            root.schedule.Execute(Refresh).Every(100);
            Refresh();
            return root;
        }

        private void Refresh()
        {
            if (controller == null)
            {
                controller = Object.FindFirstObjectByType<SkyController>();
                serializedController = controller != null ? new SerializedObject(controller) : null;
            }

            bool hasController = controller != null;
            slider.SetEnabled(hasController);
            createSkyButton.style.display = hasController ? DisplayStyle.None : DisplayStyle.Flex;
            occlusionSection.style.display = hasController ? DisplayStyle.Flex : DisplayStyle.None;

            if (!hasController)
            {
                timeLabel.text = "--:--";
                return;
            }

            float hours = controller.TimeOfDay;
            slider.SetValueWithoutNotify(hours);
            timeLabel.text = FormatHours(hours);
            RefreshOcclusion();
        }

        // ---------------------------------------------------------------- Baked ambient occlusion

        private VisualElement CreateOcclusionSection()
        {
            occlusionSection = new VisualElement();
            occlusionSection.style.marginTop = 4f;

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;

            var title = new Label("AO");
            title.tooltip = "How dark the baked ambient occlusion is. 0 turns it off, 1 shows it as baked, 2 makes it twice as dark.";
            title.style.minWidth = 24f;
            row.Add(title);

            darknessSlider = new Slider(0f, 4f);
            darknessSlider.tooltip = title.tooltip;
            darknessSlider.style.flexGrow = 1f;
            darknessSlider.RegisterValueChangedCallback(changeEvent => SetDarkness(changeEvent.newValue));
            row.Add(darknessSlider);

            darknessLabel = new Label("1.00");
            darknessLabel.style.minWidth = 40f;
            darknessLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(darknessLabel);

            occlusionSection.Add(row);

            bakeButton = new Button(BakeOrCancel) { text = "Bake Ambient Occlusion" };
            bakeButton.tooltip = "Bakes sky occlusion lightmaps for static objects (Contribute GI). Bake again after moving them.";
            occlusionSection.Add(bakeButton);

            bakeStatus = new Label();
            bakeStatus.style.whiteSpace = WhiteSpace.Normal;
            bakeStatus.style.fontSize = 10f;
            bakeStatus.style.maxWidth = 220f;
            occlusionSection.Add(bakeStatus);
            return occlusionSection;
        }

        private void RefreshOcclusion()
        {
            serializedController.Update();
            float darkness = serializedController.FindProperty("ambientOcclusionDarkness").floatValue;
            darknessSlider.SetValueWithoutNotify(darkness);
            darknessLabel.text = darkness.ToString("0.00");

            bakeButton.text = SkyLightingBaker.IsBaking ? "Cancel Bake" : "Bake Ambient Occlusion";
            string status = SkyLightingBaker.Status;
            bakeStatus.text = status ?? string.Empty;
            bakeStatus.style.display = string.IsNullOrEmpty(status) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void SetDarkness(float darkness)
        {
            if (controller == null)
            {
                return;
            }

            // Same path as the time slider: undoable, marks the scene dirty, and pushed to the shader
            // globals right away so the Scene view updates while dragging.
            serializedController.Update();
            serializedController.FindProperty("ambientOcclusionDarkness").floatValue = darkness;
            serializedController.ApplyModifiedProperties();
            controller.Apply();
            darknessLabel.text = darkness.ToString("0.00");
            SceneView.RepaintAll();
        }

        private void BakeOrCancel()
        {
            if (SkyLightingBaker.IsBaking)
            {
                SkyLightingBaker.Cancel();
            }
            else if (controller != null)
            {
                SkyLightingBaker.BakeAmbientOcclusion(controller);
            }

            RefreshOcclusion();
        }

        private void CreateSky()
        {
            SkyController created = CozySkySetup.CreateSkyAskingUser(null);
            if (created != null)
            {
                controller = created;
                serializedController = new SerializedObject(created);
            }

            Refresh();
        }

        private void SetTime(float hours)
        {
            if (controller == null)
            {
                return;
            }

            // Written through SerializedObject so the change can be undone and marks the scene dirty,
            // the same as dragging the Inspector slider.
            serializedController.Update();
            serializedController.FindProperty("timeOfDay").floatValue = hours;
            serializedController.ApplyModifiedProperties();

            // Apply pushes the new sun, moon, sky colors and shader globals at once, so the Scene view
            // updates while dragging instead of on the controller's next update.
            controller.Apply();
            timeLabel.text = FormatHours(hours);
            SceneView.RepaintAll();
        }

        private static string FormatHours(float hours)
        {
            int totalMinutes = Mathf.FloorToInt(hours * 60f) % (24 * 60);
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }
    }
}
#endif
