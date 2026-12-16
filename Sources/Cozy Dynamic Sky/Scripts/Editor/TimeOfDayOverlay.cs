// Compiled by the package's runtime assembly, so it stays inside UNITY_EDITOR (see AGENTS.md).
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Scene view overlay for the Cozy sky, next to the built-in ones such as Cameras. It drives the
    /// first Sky Controller in the open scenes, so the day can be previewed without selecting the sky.
    /// Three sections: Time of Day (preset buttons and a slider), Fog (the profile's fog density, as the
    /// same 0 to 1 slider as in the Sky Profile Inspector) and Ambient Occlusion (darkness, spread and the
    /// Bake button, the same as in the Sky Controller Inspector). Show or hide it from the Scene view's
    /// Overlays menu (the ` key).
    /// </summary>
    [Overlay(typeof(SceneView), OverlayId, "Cozy Time of Day", true)]
    [Icon(IconPath)] // a cloud; Unity picks the d_ file of the same folder in the dark editor skin
    public class TimeOfDayOverlay : Overlay
    {
        private const string OverlayId = "cozy-shaders-time-of-day";
        private const string IconPath = "Packages/com.shaderfactory.cozyshaders/Sources/Cozy Dynamic Sky/Scripts/Editor/Icons/CozyCloud.png";
        private const float HoursPerDay = 24f;

        // Preset buttons: a fraction of the day and the label shown on the button.
        private static readonly (float fraction, string label)[] Presets =
        {
            (0f, "0%"), (0.125f, "12.5%"), (0.25f, "25%"), (0.5f, "Noon"), (0.75f, "75%"), (0.875f, "87.5%"), (1f, "100%"),
        };

        private SkyController controller;
        private SerializedObject serializedController;
        private VisualElement skySections;
        private Slider slider;
        private Label timeLabel;
        private Button createSkyButton;
        private Slider fogSlider;
        private Label fogLabel;
        private Slider darknessSlider;
        private Label darknessLabel;
        private Slider spreadSlider;
        private Label spreadLabel;
        private Button bakeButton;
        private Label bakeStatus;

        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement();
            root.style.minWidth = 300f; // room for the seven preset buttons

            // Without a sky in the scene there is nothing to drive, so offer the same setup as
            // GameObject > Cozy Shaders > Cozy Sky.
            createSkyButton = new Button(CreateSky) { text = "Create Cozy Sky" };
            root.Add(createSkyButton);

            skySections = new VisualElement();
            skySections.Add(CreateTimeSection());
            skySections.Add(CreateFogSection());
            skySections.Add(CreateOcclusionSection());
            root.Add(skySections);

            // The values also change from the Inspector and, in Play mode, on their own, so the
            // controls follow the controller instead of only writing to it.
            root.schedule.Execute(Refresh).Every(100);
            Refresh();
            return root;
        }

        // ---------------------------------------------------------------- Layout helpers

        private static VisualElement Section(string title)
        {
            var section = new VisualElement();
            section.style.marginTop = 2f;
            section.style.marginBottom = 4f;
            section.style.paddingLeft = 6f;
            section.style.paddingRight = 6f;
            section.style.paddingTop = 4f;
            section.style.paddingBottom = 6f;
            section.style.backgroundColor = new Color(0f, 0f, 0f, 0.15f);
            section.style.borderTopLeftRadius = 4f;
            section.style.borderTopRightRadius = 4f;
            section.style.borderBottomLeftRadius = 4f;
            section.style.borderBottomRightRadius = 4f;

            var header = new Label(title);
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginBottom = 3f;
            section.Add(header);
            return section;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        private static Label ValueLabel(string text)
        {
            var label = new Label(text);
            label.style.minWidth = 40f;
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            return label;
        }

        private static Slider LabeledSlider(VisualElement row, string name, string tooltip, float min, float max)
        {
            var title = new Label(name) { tooltip = tooltip };
            title.style.minWidth = 52f;
            row.Add(title);

            var slider = new Slider(min, max) { tooltip = tooltip };
            slider.style.flexGrow = 1f;
            row.Add(slider);
            return slider;
        }

        // ---------------------------------------------------------------- Time of day

        private VisualElement CreateTimeSection()
        {
            VisualElement section = Section("Time of Day");

            var presets = Row();
            presets.style.marginBottom = 2f;
            foreach ((float fraction, string label) in Presets)
            {
                float hours = fraction * HoursPerDay;
                var button = new Button(() => SetTime(hours)) { text = label, tooltip = FormatHours(hours) };
                button.style.flexGrow = 1f;
                button.style.flexBasis = 0f;
                button.style.marginLeft = 1f;
                button.style.marginRight = 1f;
                presets.Add(button);
            }

            section.Add(presets);

            var row = Row();
            slider = new Slider(0f, HoursPerDay);
            slider.style.flexGrow = 1f;
            slider.RegisterValueChangedCallback(changeEvent => SetTime(changeEvent.newValue));
            row.Add(slider);
            timeLabel = ValueLabel("--:--");
            row.Add(timeLabel);
            section.Add(row);
            return section;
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
            slider.SetValueWithoutNotify(hours);
            timeLabel.text = FormatHours(hours);
            SceneView.RepaintAll();
        }

        private static string FormatHours(float hours)
        {
            // 24:00 is the end of the day; show it as such instead of wrapping to 00:00.
            if (hours >= HoursPerDay)
            {
                return "24:00";
            }

            int totalMinutes = Mathf.FloorToInt(hours * 60f);
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }

        // ---------------------------------------------------------------- Fog

        private VisualElement CreateFogSection()
        {
            VisualElement section = Section("Fog");

            var row = Row();
            fogSlider = LabeledSlider(row, "Density",
                "How thick the fog is (saved in the Sky Profile). 0 is no fog, 1 is a fog density of 0.01.", 0f, 1f);
            fogSlider.RegisterValueChangedCallback(changeEvent => SetFog(changeEvent.newValue));
            fogLabel = ValueLabel("0.00");
            row.Add(fogLabel);
            section.Add(row);
            return section;
        }

        private void SetFog(float slider)
        {
            SkyProfile profile = controller != null ? controller.Profile : null;
            if (profile == null)
            {
                return;
            }

            // The density lives on the profile asset, so the change is recorded on it (undoable, saved
            // with the asset), the same as moving the slider in the Sky Profile Inspector.
            Undo.RecordObject(profile, "Change Fog Density");
            profile.fogDensity = slider * FogDensitySliderAttribute.MaxDensity;
            EditorUtility.SetDirty(profile);
            controller.Apply();
            fogLabel.text = slider.ToString("0.00");
            SceneView.RepaintAll();
        }

        private void RefreshFog()
        {
            SkyProfile profile = controller.Profile;
            fogSlider.SetEnabled(profile != null);
            if (profile == null)
            {
                fogLabel.text = "--";
                return;
            }

            float slider = profile.fogDensity / FogDensitySliderAttribute.MaxDensity;
            fogSlider.SetValueWithoutNotify(Mathf.Clamp01(slider));
            fogLabel.text = slider.ToString("0.00");
        }

        // ---------------------------------------------------------------- Baked ambient occlusion

        private VisualElement CreateOcclusionSection()
        {
            VisualElement section = Section("Ambient Occlusion");

            var darknessRow = Row();
            darknessSlider = LabeledSlider(darknessRow, "Darkness",
                "How dark the baked ambient occlusion is. 0 turns it off, 1 shows it as baked, 2 makes it twice as dark.", 0f, 4f);
            darknessSlider.RegisterValueChangedCallback(changeEvent => SetFloat("ambientOcclusionDarkness", changeEvent.newValue));
            darknessLabel = ValueLabel("1.00");
            darknessRow.Add(darknessLabel);
            section.Add(darknessRow);

            var spreadRow = Row();
            spreadSlider = LabeledSlider(spreadRow, "Spread",
                "How far the shading reaches out from corners. 0 keeps the baked size; below 0 pulls it tight into the corners.", -0.95f, 4f);
            spreadSlider.RegisterValueChangedCallback(changeEvent => SetFloat("ambientOcclusionSpread", changeEvent.newValue));
            spreadLabel = ValueLabel("0.00");
            spreadRow.Add(spreadLabel);
            section.Add(spreadRow);

            bakeButton = new Button(BakeOrCancel) { text = "Bake Ambient Occlusion" };
            bakeButton.tooltip = "Bakes sky occlusion lightmaps for static objects (Contribute GI). Bake again after moving them.";
            bakeButton.style.marginTop = 4f;
            section.Add(bakeButton);

            bakeStatus = new Label();
            bakeStatus.style.whiteSpace = WhiteSpace.Normal;
            bakeStatus.style.fontSize = 10f;
            bakeStatus.style.maxWidth = 240f;
            section.Add(bakeStatus);
            return section;
        }

        private void SetFloat(string property, float value)
        {
            if (controller == null)
            {
                return;
            }

            // Same path as the time slider: undoable, marks the scene dirty, and pushed to the shader
            // globals right away so the Scene view updates while dragging.
            serializedController.Update();
            serializedController.FindProperty(property).floatValue = value;
            serializedController.ApplyModifiedProperties();
            controller.Apply();
            RefreshOcclusion();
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

        // ---------------------------------------------------------------- Refresh

        private void Refresh()
        {
            if (controller == null)
            {
                controller = Object.FindFirstObjectByType<SkyController>();
                serializedController = controller != null ? new SerializedObject(controller) : null;
            }

            bool hasController = controller != null;
            createSkyButton.style.display = hasController ? DisplayStyle.None : DisplayStyle.Flex;
            skySections.style.display = hasController ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasController)
            {
                return;
            }

            float hours = controller.TimeOfDay;
            slider.SetValueWithoutNotify(hours);
            timeLabel.text = FormatHours(hours);
            RefreshFog();
            RefreshOcclusion();
        }

        private void RefreshOcclusion()
        {
            serializedController.Update();
            float darkness = serializedController.FindProperty("ambientOcclusionDarkness").floatValue;
            darknessSlider.SetValueWithoutNotify(darkness);
            darknessLabel.text = darkness.ToString("0.00");
            float spread = serializedController.FindProperty("ambientOcclusionSpread").floatValue;
            spreadSlider.SetValueWithoutNotify(spread);
            spreadLabel.text = spread.ToString("0.00");

            bakeButton.text = SkyLightingBaker.IsBaking ? "Cancel Bake" : "Bake Ambient Occlusion";
            string status = SkyLightingBaker.Status;
            bakeStatus.text = status ?? string.Empty;
            bakeStatus.style.display = string.IsNullOrEmpty(status) ? DisplayStyle.None : DisplayStyle.Flex;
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
    }
}
#endif