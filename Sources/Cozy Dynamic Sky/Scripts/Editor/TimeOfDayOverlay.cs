// Compiled by the package's runtime assembly, so it stays inside UNITY_EDITOR (see AGENTS.md).
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// "Cozy Shader Scene Settings": Scene view overlay next to the built-in ones such as Cameras, with two
    /// tabs.
    /// Time drives the first Sky Controller in the open scenes, so the day can be previewed without
    /// selecting the sky: Time of Day (preset buttons and a slider), Fog (the profile's fog density, as the
    /// same 0 to 1 slider as in the Sky Profile Inspector), Clouds (the profile's cloud density) and Ambient Occlusion (darkness, spread and the
    /// Bake button, the same as in the Sky Controller Inspector).
    /// Terrain selects the scene's terrain material, its prefab or the terrain object, without hunting for
    /// them in the Project and Hierarchy windows.
    /// Show or hide it from the Scene view's Overlays menu (the ` key). The id and class keep their old
    /// time-of-day names so the overlay stays where it was placed.
    /// </summary>
    [Overlay(typeof(SceneView), OverlayId, "Cozy Shader Scene Settings", true)]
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

        // Tabs. The open tab is remembered per user (EditorPrefs), across editor restarts.
        private enum Tab { Time, Terrain }
        private const string TabPrefKey = "ShaderFactory.CozyShaders.SceneSettings.Tab";
        private Tab currentTab;
        private Button timeTabButton;
        private Button terrainTabButton;
        private VisualElement timePanel;
        private VisualElement terrainPanel;

        private Terrain terrain;
        private Label terrainName;

        // Look of the terrain material: (shader property, label, min, max, tooltip). Only the ones the
        // terrain's material has are shown, so another terrain shader just shows fewer controls.
        private static readonly (string property, string label, float min, float max, string tooltip)[] LookSliders =
        {
            ("_HeightStrength", "Height Strength", 0f, 2f, "How far each layer's height pushes the painted edges (rocks poking through the grass)."),
            ("_HeightTransition", "Height Transition", 0.01f, 1f, "How soft the edge between layers is. Lower is crisper."),
            ("_AmbientBoost", "Ambient Boost", 0f, 4f, "How much the sky's ambient light brightens the terrain."),
            ("_Roughness_Bias", "Roughness Bias", 0f, 1f, "Strength of the specular highlight on the terrain."),
        };
        private const string ColorTintProperty = "_Color_Tint";
        private Material lookMaterial;
        private VisualElement lookSection;
        private readonly System.Collections.Generic.Dictionary<string, (Slider slider, Label value)> lookControls =
            new System.Collections.Generic.Dictionary<string, (Slider slider, Label value)>();
        private ColorField tintField;

        // One row per Terrain Layer of the terrain, rebuilt when the layers change.
        private VisualElement layersSection;
        private VisualElement layerRows;
        private TerrainLayer[] shownLayers;
        private readonly System.Collections.Generic.List<System.Action> layerRefreshers = new System.Collections.Generic.List<System.Action>();
        private Button selectMaterialButton;
        private Button selectPrefabAndObjectButton;

        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement();
            root.style.minWidth = 300f; // room for the seven preset buttons

            root.Add(CreateTabs());

            timePanel = new VisualElement();
            // Without a sky in the scene there is nothing to drive, so offer the same setup as
            // GameObject > Cozy Shaders > Cozy Sky.
            createSkyButton = new Button(CreateSky) { text = "Create Cozy Sky" };
            timePanel.Add(createSkyButton);

            skySections = new VisualElement();
            skySections.Add(CreateTimeSection());
            skySections.Add(CreateFogSection());
            skySections.Add(CreateCloudsSection());
            skySections.Add(CreateAmbientSection());
            skySections.Add(CreateOcclusionSection());
            skySections.Add(CreateNightLightsSection());
            timePanel.Add(skySections);
            root.Add(timePanel);

            terrainPanel = CreateTerrainPanel();
            root.Add(terrainPanel);

            ShowTab((Tab)EditorPrefs.GetInt(TabPrefKey, (int)Tab.Time));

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

        // ---------------------------------------------------------------- Tabs

        private VisualElement CreateTabs()
        {
            var tabs = Row();
            tabs.style.marginBottom = 4f;
            timeTabButton = TabButton("Time", Tab.Time);
            terrainTabButton = TabButton("Terrain", Tab.Terrain);
            tabs.Add(timeTabButton);
            tabs.Add(terrainTabButton);
            return tabs;
        }

        private Button TabButton(string text, Tab tab)
        {
            var button = new Button(() => ShowTab(tab)) { text = text };
            button.style.flexGrow = 1f;
            button.style.flexBasis = 0f;
            button.style.marginLeft = 1f;
            button.style.marginRight = 1f;
            return button;
        }

        private void ShowTab(Tab tab)
        {
            currentTab = tab;
            EditorPrefs.SetInt(TabPrefKey, (int)tab);
            timePanel.style.display = tab == Tab.Time ? DisplayStyle.Flex : DisplayStyle.None;
            terrainPanel.style.display = tab == Tab.Terrain ? DisplayStyle.Flex : DisplayStyle.None;

            // The open tab reads as pressed: bold text on a lighter background.
            StyleTabButton(timeTabButton, tab == Tab.Time);
            StyleTabButton(terrainTabButton, tab == Tab.Terrain);
            Refresh();
        }

        private static void StyleTabButton(Button button, bool selected)
        {
            button.style.unityFontStyleAndWeight = selected ? FontStyle.Bold : FontStyle.Normal;
            button.style.backgroundColor = selected ? new StyleColor(new Color(1f, 1f, 1f, 0.18f)) : new StyleColor(StyleKeyword.Null);
        }

        // ---------------------------------------------------------------- Terrain

        private VisualElement CreateTerrainPanel()
        {
            VisualElement section = Section("Terrain");

            terrainName = new Label();
            terrainName.style.marginBottom = 3f;
            terrainName.style.whiteSpace = WhiteSpace.Normal;
            section.Add(terrainName);

            selectMaterialButton = new Button(SelectTerrainMaterial) { text = "Select Terrain Material" };
            selectMaterialButton.tooltip = "Selects the material the terrain renders with (its Material setting), to edit it in the Inspector.";
            section.Add(selectMaterialButton);

            selectPrefabAndObjectButton = new Button(SelectTerrainPrefabAndObject) { text = "Select Terrain Prefab and Object" };
            selectPrefabAndObjectButton.tooltip =
                "Selects the terrain object in the scene (Hierarchy) together with the prefab asset it comes from (Project window).";
            section.Add(selectPrefabAndObjectButton);

            var panel = new VisualElement();
            panel.Add(section);
            panel.Add(CreateLookSection());
            panel.Add(CreateLayersSection());
            return panel;
        }

        // ---- Look: sliders that edit the terrain material

        private VisualElement CreateLookSection()
        {
            lookSection = Section("Look");
            foreach ((string property, string label, float min, float max, string tooltip) in LookSliders)
            {
                var row = Row();
                Slider slider = LabeledSlider(row, label, tooltip, min, max);
                row.Q<Label>().style.minWidth = 110f;
                Label value = ValueLabel("0.00");
                row.Add(value);
                string propertyName = property;
                slider.RegisterValueChangedCallback(changeEvent => SetLookFloat(propertyName, changeEvent.newValue));
                lookControls[property] = (slider, value);
                lookSection.Add(row);
            }

            tintField = new ColorField("Color Tint") { showAlpha = false, tooltip = "Multiplies the color of the whole terrain." };
            tintField.labelElement.style.minWidth = 110f;
            tintField.RegisterValueChangedCallback(changeEvent => SetLookColor(changeEvent.newValue));
            lookSection.Add(tintField);
            return lookSection;
        }

        private void SetLookFloat(string property, float value)
        {
            if (lookMaterial == null)
            {
                return;
            }

            // Recorded on the material asset: undoable and saved with it, the same as its Inspector.
            Undo.RecordObject(lookMaterial, "Change Terrain " + property);
            lookMaterial.SetFloat(property, value);
            EditorUtility.SetDirty(lookMaterial);
            lookControls[property].value.text = value.ToString("0.00");
            SceneView.RepaintAll();
        }

        private void SetLookColor(Color color)
        {
            if (lookMaterial == null)
            {
                return;
            }

            Undo.RecordObject(lookMaterial, "Change Terrain Color Tint");
            lookMaterial.SetColor(ColorTintProperty, color);
            EditorUtility.SetDirty(lookMaterial);
            SceneView.RepaintAll();
        }

        private void RefreshLook(Material material)
        {
            lookMaterial = material;
            lookSection.style.display = material != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (material == null)
            {
                return;
            }

            foreach (var pair in lookControls)
            {
                bool has = material.HasProperty(pair.Key);
                pair.Value.slider.parent.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                if (has)
                {
                    float value = material.GetFloat(pair.Key);
                    pair.Value.slider.SetValueWithoutNotify(value);
                    pair.Value.value.text = value.ToString("0.00");
                }
            }

            bool hasTint = material.HasProperty(ColorTintProperty);
            tintField.style.display = hasTint ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasTint)
            {
                tintField.SetValueWithoutNotify(material.GetColor(ColorTintProperty));
            }
        }

        // ---- Layers: the Terrain Layer assets the terrain paints with

        private VisualElement CreateLayersSection()
        {
            // The overlay can build its panel again (docking, layout changes) while keeping this object, so
            // forget the rows of the old panel: the next refresh builds them in the new one.
            shownLayers = null;
            layerRefreshers.Clear();
            layersSection = Section("Layers");
            layerRows = new VisualElement();
            layersSection.Add(layerRows);
            return layersSection;
        }

        private void RefreshLayers(Terrain target)
        {
            TerrainLayer[] layers = target != null && target.terrainData != null ? target.terrainData.terrainLayers : null;
            layersSection.style.display = layers != null && layers.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (layers == null)
            {
                shownLayers = null;
                return;
            }

            // Rebuilt only when the list of layers changes, so the sliders keep working while dragged.
            if (!SameLayers(layers, shownLayers))
            {
                shownLayers = (TerrainLayer[])layers.Clone();
                layerRows.Clear();
                layerRefreshers.Clear();
                foreach (TerrainLayer layer in shownLayers)
                {
                    if (layer != null)
                    {
                        layerRows.Add(CreateLayerRow(layer));
                    }
                }
            }

            foreach (System.Action refresh in layerRefreshers)
            {
                refresh();
            }
        }

        private static bool SameLayers(TerrainLayer[] a, TerrainLayer[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }

        private VisualElement CreateLayerRow(TerrainLayer layer)
        {
            var box = new VisualElement();
            box.style.marginTop = 3f;
            box.style.paddingTop = 2f;
            box.style.borderTopWidth = 1f;
            box.style.borderTopColor = new Color(1f, 1f, 1f, 0.08f);

            var title = new Button(() => Select(layer)) { text = layer.name, tooltip = "Selects this Terrain Layer asset." };
            title.style.unityTextAlign = TextAnchor.MiddleLeft;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            box.Add(title);

            // Size: meters per texture repeat. Square, the way the Quiet Falls importer creates layers.
            AddLayerSlider(box, layer, "Size (m)", "Meters the texture covers before it repeats.", 0.25f, 16f,
                () => layer.tileSize.x, value => layer.tileSize = new Vector2(value, value));
            AddLayerSlider(box, layer, "Normal Scale", "Strength of this layer's normal map.", 0f, 2f,
                () => layer.normalScale, value => layer.normalScale = value);
            AddLayerSlider(box, layer, "Smoothness", "How shiny this layer is.", 0f, 1f,
                () => layer.smoothness, value => layer.smoothness = value);
            return box;
        }

        private void AddLayerSlider(VisualElement box, TerrainLayer layer, string label, string tooltip, float min, float max,
            System.Func<float> read, System.Action<float> write)
        {
            var row = Row();
            Slider slider = LabeledSlider(row, label, tooltip, min, max);
            row.Q<Label>().style.minWidth = 110f;
            Label value = ValueLabel("0.00");
            row.Add(value);
            slider.RegisterValueChangedCallback(changeEvent =>
            {
                // Recorded on the Terrain Layer asset (undoable, saved), the same as its Inspector.
                Undo.RecordObject(layer, "Change " + layer.name + " " + label);
                write(changeEvent.newValue);
                EditorUtility.SetDirty(layer);
                value.text = changeEvent.newValue.ToString("0.00");
                SceneView.RepaintAll();
            });
            layerRefreshers.Add(() =>
            {
                if (layer == null)
                {
                    return;
                }

                float current = read();
                slider.SetValueWithoutNotify(current);
                value.text = current.ToString("0.00");
            });
            box.Add(row);
        }

        /// <summary>
        /// The terrain the buttons act on: the one the selection belongs to, when a terrain (or something
        /// inside it) is selected; otherwise Unity's active terrain, or the first terrain in the open scenes.
        /// </summary>
        private static Terrain FindTerrain()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected != null && selected.scene.IsValid())
            {
                Terrain selectedTerrain = selected.GetComponentInParent<Terrain>();
                if (selectedTerrain != null)
                {
                    return selectedTerrain;
                }
            }

            return Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindFirstObjectByType<Terrain>();
        }

        private static GameObject TerrainPrefabAsset(Terrain sceneTerrain)
        {
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sceneTerrain.gameObject);
            return string.IsNullOrEmpty(prefabPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        }

        private void SelectTerrainMaterial()
        {
            Terrain target = FindTerrain();
            if (target != null && target.materialTemplate != null)
            {
                Select(target.materialTemplate);
            }
        }

        // Both at once: the scene object is the active one (so the Scene view tools act on it) and the
        // prefab asset is highlighted in the Project window. A terrain that is not a prefab selects alone.
        private void SelectTerrainPrefabAndObject()
        {
            Terrain target = FindTerrain();
            if (target == null)
            {
                return;
            }

            GameObject prefab = TerrainPrefabAsset(target);
            if (prefab == null)
            {
                Select(target.gameObject);
                return;
            }

            // The first object becomes the active one. (Setting activeGameObject would drop the prefab.)
            Selection.objects = new Object[] { target.gameObject, prefab };
            EditorGUIUtility.PingObject(prefab);
        }

        private static void Select(Object target)
        {
            Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        }

        private void RefreshTerrain()
        {
            terrain = FindTerrain();
            if (terrain == null)
            {
                terrainName.text = "No terrain in the open scenes.";
                selectMaterialButton.SetEnabled(false);
                selectPrefabAndObjectButton.SetEnabled(false);
                RefreshLook(null);
                RefreshLayers(null);
                return;
            }

            GameObject prefab = TerrainPrefabAsset(terrain);
            terrainName.text = terrain.gameObject.name;
            selectMaterialButton.SetEnabled(terrain.materialTemplate != null);
            selectMaterialButton.text = terrain.materialTemplate != null
                ? $"Select Terrain Material ({terrain.materialTemplate.name})"
                : "Select Terrain Material (none set)";
            selectPrefabAndObjectButton.SetEnabled(true);
            selectPrefabAndObjectButton.text = prefab != null
                ? $"Select Terrain Prefab and Object ({prefab.name})"
                : "Select Terrain Object (not a prefab)";
            RefreshLook(terrain.materialTemplate);
            RefreshLayers(terrain);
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

        // ---------------------------------------------------------------- Clouds

        private Slider cloudDensitySlider;
        private Label cloudDensityLabel;

        private VisualElement CreateCloudsSection()
        {
            VisualElement section = Section("Clouds");

            var row = Row();
            cloudDensitySlider = LabeledSlider(row, "Density",
                "How much of the sky the clouds cover (saved in the Sky Profile), the same as Cloud Density in the Sky Profile Inspector.", 0f, 1f);
            cloudDensitySlider.RegisterValueChangedCallback(changeEvent => SetCloudDensity(changeEvent.newValue));
            cloudDensityLabel = ValueLabel("0.00");
            row.Add(cloudDensityLabel);
            section.Add(row);
            return section;
        }

        private void SetCloudDensity(float density)
        {
            SkyProfile profile = controller != null ? controller.Profile : null;
            if (profile == null)
            {
                return;
            }

            // Lives on the profile asset like the fog density: recorded on it (undoable, saved with the asset).
            Undo.RecordObject(profile, "Change Cloud Density");
            profile.cloudDensity = density;
            EditorUtility.SetDirty(profile);
            controller.Apply();
            cloudDensityLabel.text = density.ToString("0.00");
            SceneView.RepaintAll();
        }

        private void RefreshClouds()
        {
            SkyProfile profile = controller.Profile;
            cloudDensitySlider.SetEnabled(profile != null);
            if (profile == null)
            {
                cloudDensityLabel.text = "--";
                return;
            }

            cloudDensitySlider.SetValueWithoutNotify(profile.cloudDensity);
            cloudDensityLabel.text = profile.cloudDensity.ToString("0.00");
        }

        // ---------------------------------------------------------------- Baked ambient occlusion

        private Slider ambientSlider;
        private Label ambientLabel;
        private Slider saturationSlider;
        private Label saturationLabel;

        private VisualElement CreateAmbientSection()
        {
            VisualElement section = Section("Ambient Light");
            var row = Row();
            ambientSlider = LabeledSlider(row, "Brightness",
                "How bright the sky's ambient light is on every Cozy shader. 2 is the default look, 1 is about as bright as URP Lit, 0 turns it off.", 0f, 4f);
            ambientSlider.RegisterValueChangedCallback(changeEvent => SetFloat("ambientBrightness", changeEvent.newValue));
            ambientLabel = ValueLabel("2.00");
            row.Add(ambientLabel);
            section.Add(row);

            var saturationRow = Row();
            saturationSlider = LabeledSlider(saturationRow, "Saturation",
                "How much of the Sky Profile's ambient color tints the shade by day. 1 is the profile's color as it is; lower is more neutral and brighter. The night does not change.", 0f, 1f);
            saturationSlider.RegisterValueChangedCallback(changeEvent => SetFloat("ambientSaturation", changeEvent.newValue));
            saturationLabel = ValueLabel("0.50");
            saturationRow.Add(saturationLabel);
            section.Add(saturationRow);
            return section;
        }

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

        // ---------------------------------------------------------------- Night lights

        private Slider reliefSlider;
        private Label reliefLabel;

        private VisualElement CreateNightLightsSection()
        {
            VisualElement section = Section("Night Lights");
            var reliefRow = Row();
            reliefSlider = LabeledSlider(reliefRow, "Relief",
                "How strongly the night lights follow the normal-map detail (the side of a rock facing a lamp lit, the far side darker). 0 is flat, as baked; 1 normal; higher exaggerates. Material Quality High only.", 0f, 4f);
            reliefSlider.RegisterValueChangedCallback(changeEvent => SetFloat("nightLightRelief", changeEvent.newValue));
            reliefLabel = ValueLabel("1.00");
            reliefRow.Add(reliefLabel);
            section.Add(reliefRow);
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
            if (timePanel == null)
            {
                return; // still building the panel
            }

            if (currentTab == Tab.Terrain)
            {
                RefreshTerrain();
                return;
            }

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
            RefreshClouds();
            RefreshOcclusion();
        }

        private void RefreshOcclusion()
        {
            serializedController.Update();
            float brightness = serializedController.FindProperty("ambientBrightness").floatValue;
            ambientSlider.SetValueWithoutNotify(brightness);
            ambientLabel.text = brightness.ToString("0.00");
            float saturation = serializedController.FindProperty("ambientSaturation").floatValue;
            saturationSlider.SetValueWithoutNotify(saturation);
            saturationLabel.text = saturation.ToString("0.00");
            float darkness = serializedController.FindProperty("ambientOcclusionDarkness").floatValue;
            darknessSlider.SetValueWithoutNotify(darkness);
            darknessLabel.text = darkness.ToString("0.00");
            float spread = serializedController.FindProperty("ambientOcclusionSpread").floatValue;
            spreadSlider.SetValueWithoutNotify(spread);
            spreadLabel.text = spread.ToString("0.00");
            float relief = serializedController.FindProperty("nightLightRelief").floatValue;
            reliefSlider.SetValueWithoutNotify(relief);
            reliefLabel.text = relief.ToString("0.00");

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