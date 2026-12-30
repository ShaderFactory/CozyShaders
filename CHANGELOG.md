# Changelog

All notable changes to Cozy Shaders are recorded here. The package follows
[Semantic Versioning](https://semver.org/).

## [1.8.3] - 2026-12-30

### Changed
- The **Terrain Demo** sample's Sky Profile has the sun and moon settings tuned in the test project: sun glow strength 0.412,
  moon size 0.049, moon glow size 9.13 and strength 0.732, a lighter moon glow color. It uses the package's sun and
  moon sprites.

## [1.8.2] - 2026-12-29

### Changed
- The moon is faint and see-through at sunset and gets stronger as the sun sinks, until the sky is dark. The same
  backwards at dawn. Its glow and its light on the clouds follow. It depends on the height of the sun, so it works with
  any Sky Profile.
- Lighter colors in the hand-painted moon.

## [1.8.1] - 2026-12-29

### Changed
- The moon sprite (`CozyMoon`) is now a hand-painted one, at 2048 x 2048. The Default Sky Profile, new profiles and
  profiles with an empty **Moon Sprite** all show it.

## [1.8.0] - 2026-12-29

### Added
- The large glow around the sun and the moon is drawn by the sky shader: **Sun Glow Color**, **Size** and **Strength**,
  and the same for the moon, in the Sky Profile. Strength 0 turns it off.

### Changed
- The disc of the sun and moon sprites is now 70% of the image wide instead of a quarter, with only a short glow painted
  around it, so most of the texture goes to the disc. The sun and moon keep their size in the sky. A sprite made for
  1.7.0 needs its middle 36% cropped out (1463 of 4096 pixels).

## [1.7.0] - 2026-12-29

### Added
- The sun is now a sprite with a soft edge and its glow painted in (`CozySun`), instead of a disc cut in the shader
  with jagged edges. **Sun Sprite** in the Sky Profile takes another image: the disc in the middle, a quarter of the
  image wide, on a transparent background.
- The sky has a moon, opposite the sun: **Moon Sprite** (`CozyMoon`), **Moon Size**, **Moon Disc Color** and
  **Moon Disc Intensity** in the Sky Profile. Moon Disc Intensity 0 hides it.
- Profiles made before this version show the package's sprites while their fields are empty.
- The clouds in front of the moon glow too, weaker than in front of the sun.

### Changed
- Clouds in front of the sun shine much more: a stronger silver lining on their outline, and light that comes through
  the cloud around the sun. **Cloud Silver Lining** scales both; 1 is now brighter than before.
- The sun keeps its brightness down to the horizon and sinks behind it, instead of fading as it gets low. Its disc is
  close to white, with the **Sun Disc Color** on the rim and the glow.
- Cozy Water reflects the sun with a soft edge and the same color. The glow and the moon are not reflected.

### Fixed
- Far from the world's origin the clouds were drawn slightly off from the sun and from their shadows on the ground.

## [1.6.1] - 2026-12-29

### Fixed
- The **Default Sky Profile** had no cloud paint texture, so a sky made with the setup menu showed plain cloud
  edges. It now uses `Handpainted_Grunge_001` (strength 0.685, scale 0.19) and the cloud layer colors are saved in
  the asset.

### Changed
- A new Sky Profile (Create > Cozy Shaders > Sky Profile) starts with the same painted texture, strength 0.685 and
  scale 0.19.

## [1.6.0] - 2026-12-29

First release on GitHub since 0.16.1: it gathers everything from 0.16.2 to 1.5.0 below.

### Added
- **Terrain Demo** sample (Package Manager > Cozy Shaders > Samples > Import): a terrain scene with the Cozy Dynamic
  Sky and cloud shadows, the Cozy terrain shader with four Terrain Layers (grass, dirt, rocks, sand), two trees with
  Cozy Foliage, Cozy Water, ten street lights marked Cozy Night Light and the baked sky ambient occlusion. Every
  asset it uses is inside the sample folder or the package.
- `package.json` declares its dependencies (Universal RP 17.2 or newer, which brings Shader Graph, and the Terrain
  module), so installing from the git URL in a new project pulls in what the shaders need.

### Changed
- Names that changed since 0.16.1, for code that looks shaders up by name: the layered shader is now
  **Cozy Asset** (`Cozy Shaders/Cozy Asset`, the former Cozy Lit / Cozy Surface Composite) and the simple surface
  shader is now **Cozy Lit** (`Cozy Shaders/Cozy Lit`, the former Cozy Surface). Both keep their GUIDs and
  properties, so materials keep their shader.

## [1.5.0] - 2026-12-29

### Added
- **Ambient Saturation** on the Sky Controller (0 to 1, default 0.5), also in **Cozy Shader Scene Settings > Time >
  Ambient Light**: how much of the Sky Profile's ambient color tints the shade by day. 1 is the profile's color as it is.

### Changed
- Shade is brighter and more neutral by day. The saturated blue of the ambient sky color has almost no red, so grass and
  earth out of the sun went dark and teal, however high the brightness. The profile itself, the sky, the clouds and the
  night do not change. It sets the scene's ambient light, so URP Lit materials follow it too.

## [1.4.0] - 2026-12-29

### Added
- **Ambient Brightness** on the Sky Controller (0 to 4, default 2), also in **Cozy Shader Scene Settings > Time >
  Ambient Light**: how bright the sky's ambient light is on every Cozy shader at once (Cozy Lit, Cozy Asset, Cozy
  Foliage, Cozy Water, the terrain and master shaders). The terrain's **Ambient Boost** still works on top, per material.

### Changed
- **Cozy Lighting** and **Cozy Foliage Lighting** multiply the ambient light by 2 again, as in the first version of the
  graph, instead of 1.5: shade is a third brighter by default.
- The baked ambient occlusion no longer darkens a surface just for being tilted. A wall sees only half of the sky, so
  open walls and cliffs lost about half of their ambient light and, through **On Sunlight**, of their sun. Now only
  corners, contact points and undersides go dark. No new bake is needed.

## [1.3.5] - 2026-12-29

### Changed
- The clouds are about five times cheaper to draw, and so is their shadow map: with 32 layers at 1920x1080 on an RTX 3070
  the sky went from about 11 ms to 2.5 ms. The random values of the noise come from a small texture made at startup
  instead of being computed for every layer of every pixel, and the fine noise is skipped where it cannot be seen. The
  clouds look the same; small ones far away can have a slightly different outline.

## [1.3.4] - 2026-12-29

### Changed
- The light of a low sun on the clouds is painted with the **Cloud Paint Texture** too: a few flat tones cut by its
  strokes, instead of smooth orange patches.
- The edges of the cloud layers are no longer on or off: the painted strokes cover them little by little, like a dry
  brush, with tones in between.

### Fixed
- **Cloud Contrast** works again; the layers had always been cut sharp. 0 gives wide, soft strokes; from about 3 up the
  layers are cut like paper.

## [1.3.3] - 2026-12-29

### Fixed
- The cloud layers were drawn in the wrong order: the top layer showed in front of the ones below it. Seen from the
  ground the bottom layer is the closest, so it now covers the higher ones, which show around and above it. The
  underside of the clouds is round, the widest layer being a little below the middle, so the layers still show looking
  straight up. In **Cloud Layer Colors** the left end is now the color of the underside and the right end the tops.

## [1.3.2] - 2026-12-29

### Fixed
- The Shader Graph previews of the sky failed with "undeclared identifier 'sampler_LinearRepeat'" since 1.2.0. The sky
  in the scene was not affected.

## [1.3.1] - 2026-12-29

### Fixed
- Clouds under a low sun showed loose orange patches in the middle of their shade. The sun's light was worked out once,
  on the bottom layer, and used for all of them, though the layers are shifted from one another. Each layer now finds
  its own lit side, from the large shape of the cloud, and the painted strokes only break the passage to the shade.
- The cloud layers still show inside the sunlit side, instead of melting into one flat orange.

## [1.3.0] - 2026-12-29

### Added
- **Handpainted_Grunge_001** (`Sources/Cozy Dynamic Sky/Textures`): a seamless hand-painted texture for the Sky
  Profile's **Cloud Paint Texture**.

### Changed
- Clouds under a low sun (sunrise and late afternoon) are no longer tinted yellow all over. They stay white and take
  the colors around them, the sky from above, the horizon from the sides and the ground (**Ambient Ground Color**) from
  below, and the sun lights them as a directional light: only the side turned to it goes orange. Clouds at night and
  under a white sun look the same.
- **Cloud Paint Texture** is measured from its own average gray instead of from middle gray, so a light or dark texture
  no longer makes the clouds bigger or smaller.

## [1.2.2] - 2026-12-29

### Fixed
- **Cloud Silver Lining** is visible again: since 1.2.1 it only lit a line one pixel wide. The glow now starts at the
  outline of the clouds and fades into them, strongest near the sun, still without lines between the layers.

## [1.2.1] - 2026-12-29

### Fixed
- Clouds seen toward a low sun were covered in thin bright lines, like a contour map: **Cloud Silver Lining** lit the
  edge of every layer. It now lights only the outline of the clouds against the sky.
- The bands of the cloud layers stay crisp looking straight up, where their edges used to melt into each other.

## [1.2.0] - 2026-12-29

### Added
- **Cloud Layer Colors** on the Sky Profile: a gradient with the color of each cloud layer, from the bottom layer (left,
  the wide outer band) to the top one (right, the core). At noon the colors show as picked; the sun tints them at
  sunrise and sunset, more on the top layers, and the sky tints them at night.
- **Cloud Paint Texture** on the Sky Profile, with **Cloud Paint Strength** and **Cloud Paint Scale**: a seamless
  hand-painted texture, in grays, that cuts the edge of every layer. Lighter strokes push the edge out, darker ones
  pull it in, middle gray leaves it alone. Empty keeps plain edges. The cloud shadows follow the painted edges.

### Changed
- The cloud layers show again as separate bands, each with one flat color. They no longer start at a random height per
  pixel, which blended them into a soft gradient, and no longer have soft shading inside. Existing Sky Profiles get
  this look with the default layer colors.
- **Cloud Contrast** gives much sharper edges at the same value.

## [1.1.1] - 2026-12-28

### Changed
- Clouds travel across the sky instead of changing shape in place, most visible at a high **Cloud Speed**. The small
  detail of the clouds used to drift against the wind, tearing their outline apart; it now moves with them and only
  slides slowly over the large shape. The cloud shadows follow the same motion.

## [1.1.0] - 2026-12-28

### Added
- **Cloud Shadows** component (next to the Sky Controller): the clouds of the Cozy Dynamic Sky cast shadows on the
  scene. It draws a light cookie around each camera with the sky's own cloud code and Sky Profile settings, seen
  along the sun (the moon at night), so the ground goes dark exactly where a cloud covers the sun and the shadows
  move with the clouds and the time of day. Settings: **Strength**, **Cloud Altitude** (meters, sets the size of the
  shadows), **Area Size** and **Resolution**.
- New Cozy Skies (menu and prefab) have it. For a sky already in a scene, press **Add Cloud Shadows** in the Sky
  Controller Inspector.
- Every shader that uses the **Main Light Shadows** subgraph receives the cloud shadows (Cozy Lit, Cozy Asset, Cozy
  Foliage, Cozy Water, the terrain and master shaders), without new keywords. URP Lit receives them through the
  light's cookie, if **Light Cookies** is on in the URP Asset.

### Changed
- With Cloud Shadows on, the clouds stay in place over the world while the camera moves, instead of following it.
  Without the component the sky looks the same as before.
- The package's assembly now references the URP assemblies.

## [1.0.0] - 2026-12-19

### Removed
- **MasterShader_Terrain** properties that did nothing or were left over from the old master shader: **Basecolor**
  (texture, connected to nothing), **Metallic** (no node), **Basecolor Override** (debug blend), **Roughness**
  (texture: one map stretched over the whole terrain; each layer's shine comes from its Terrain Layer Smoothness) and
  **BAKE MITIGATIOIN** (swapped the ambient light for a flat color). Materials that set them keep looking the same
  with the defaults.

### Changed
- **MasterShader_Terrain** material Inspector is regrouped: **Terrain Look** (Color Tint, Roughness Bias, Ambient
  Boost, Height Strength, Height Transition) and **Variation** (the noise that hides the repetition: **Variation
  Tiling**, **Variation Rotation**, **Variation Scale 1** and **2**, formerly Tiling, Rotation, Scale1 and Scale2;
  reference names unchanged, so saved values are kept). The per-layer values Unity fills in from the Terrain Layers
  (`_Smoothness0-3`, `_NormalScale0-3`, `_LayerHasMask0-3`) are no longer shown in the material, where editing them
  did nothing.
- **MasterShader_Terrain** sizes each Terrain Layer by its own **Size** (the Terrain Layer asset's tile size, in
  meters per repeat), so every layer can have its own scale and is set in Unity. Before, every layer used the
  material's **Tiling** (applied twice: 10 meant one repeat every 4 m on a 400 m terrain). Tiling (now **Variation Tiling**) only sets
  the scale of the noise variation that hides the repetition. Terrains whose layers keep Unity's default Size will
  look different: set each layer's Size to the size you want.
- **MasterShader_Terrain** maps its Terrain Layers triplanar (`Sources/Terrain/CozyTerrainTriplanar.hlsl`): flat
  ground keeps the top-down projection (with the same noise variation as before), while slopes and cliffs
  are projected from the sides with the texture's up always pointing up. Rocks no longer show upside down or
  sideways on slopes facing north, east or west, and cliffs are no longer stretched. The normal maps follow each
  projection.

### Added
- **Cozy Shader Scene Settings > Time > Clouds > Density**: the Sky Profile's cloud density (0 to 1), next to the
  fog density, undoable and saved in the profile.
- **Cozy Water** (`Cozy Shaders/Cozy Water`, first step, reflection only): mirrors the view ray on the surface and
  reads the reflected direction from the Cozy Dynamic Sky's gradient (zenith, horizon and ground colors) plus the
  sun disc, with the sky's own disc math (size, color, HDR intensity, fade near the horizon). The water body is
  black for now; the reflection is added on top, weighted by Schlick's Fresnel for water (2% looking straight
  down, nearly all at grazing angles). Stars, clouds and the moon are not reflected. The math is in
  `CozyWater.hlsl` (`CozySkyReflection`). The old `WaterShader` is unchanged.
- **Cozy Water** water body (transparent surface; needs Depth Texture and Opaque Texture on in the URP Asset):
  the ground is seen through the water and absorbed per channel along the view path (Beer-Lambert), so
  shallows show a tinted ground and deep water fades to the water color. **Water** properties: **Shallow
  Color** (`_ShallowColor`, also the tint of the ground), **Deep Color** (`_DeepColor`), **Depth Gradient**
  (`_DepthGradient`, meters from shallow to deep), **Visibility** (`_Visibility`, meters until the ground
  disappears) and **Refraction Strength** (`_RefractionStrength`, no visible effect until the surface has
  normals). The water color is lit by Cozy Lighting (sun, shadows, night lights, fog). The sky reflection is
  added on top and the water body is dimmed by 1 - Fresnel, so looking down shows the water and grazing views
  show the sky.
- The Sky Controller now copies the sky material's gradient shape to globals (`_CozySkyZenithBlend`,
  `_CozySkyHorizonBlend`, `_CozySkyNadirBlend`, `_CozySkyExposure`) so reflections draw the same gradient as the sky.
- **Cozy Foliage > Shadows > Self Shadow Offset** (meters, 0 to 5, default 1.5): the leaves read the sun's shadow
  from a point moved this far toward the sun, so the crown no longer shadows itself (no dark blotches inside it)
  while houses, hills and other trees still shadow it. 0 is the old look.
- **Cozy Foliage > Leaf Color** (`_LeafColor`, neutral gray by default) replaces **Tint** (`_Tint`): it is the color
  of the leaves, picked in the material. **Texture Color** (`_UseTextureColor`, 0 to 1, default 0): at 0 the leaves
  are exactly the Leaf Color and the leaf texture only cuts out their shape (no dark edges from the texture); at 1
  the Leaf Color multiplies the texture's own color, for painted leaf textures. Materials that used Tint get the
  default Leaf Color and must be set again. The model importer no longer copies the model's color into foliage
  materials.
- **Cozy Foliage** translucency: sunlight (and moonlight) shines through the leaves. Looking toward the light the
  crown glows, brightest on the edge of the crown that faces the sun; the shaded side of the crown gets a soft fill; the thin outer leaves pass
  more light than the dense inside (the crown occlusion vertex color); shadows dim it without killing it. New
  material settings **Translucency** (0 to 3, default 1), **Translucency Color** (multiplies the leaf color,
  default white) and **Translucency Sharpness** (1 to 16, default 4: how tight the glow is around the light).
- **Cozy Foliage** now lights its leaves with the new **Cozy Foliage Lighting** subgraph
  (`Sources/Shaders/SubGraphs/CozyFoliageLighting.shadersubgraph`): the Cozy Lighting without the specular
  highlight, the two reflection cubemap reads and the metallic mix, which leaves (always rough, never metallic)
  did not show but paid for on every pixel. Additional lights add diffuse light only. The look is otherwise the
  same, minus the faint 10% reflection overlay.
- **Night light relief** on **MasterShader_Terrain**: the baked light of the Cozy Night Lights now follows the
  normal-map detail (the side of a rock facing a lamp is lit, the far side darker), instead of lying flat on it.
  The lightmap keeps the sky in red and the night lights in green as before; the Sky Controller now also sends
  where the night lights are (up to 16, the closest to the camera when there are more), and the shader shades the
  detail toward them, keeping the baked amount of light. It only runs where night light reaches, and only at
  Material Quality **High**. **Sky Controller > Night lights > Night Light Relief** (0 to 4, default 1) sets how
  strong it is (0 = flat, as baked); also in **Cozy Shader Scene Settings > Time > Night Lights > Relief**. New `CozyAmbientRelief` function in `CozyAmbientOcclusion.hlsl` for other shaders.
- **Sky Controller > Quality > Material Quality** (Automatic, High, Medium, Low) sets the Material Quality keyword
  of the Cozy shaders. Automatic is High on desktop and consoles and Medium on phones and tablets, so the night
  light relief is left out on mobile (not even compiled into the variant in use).
- **Cozy Night Light** now also works in Edit mode (`[ExecuteAlways]`), so the Scene view shows the relief.
- **MasterShader_Terrain** height blend: where Terrain Layers are painted over each other, the higher parts of each
  texture win (rocks poke through the grass, grass settles between them) instead of the two fading into each other.
  The height comes from each Terrain Layer's **Mask Map** (blue channel, Unity's convention; a grayscale height map
  works as it is). Layers without a Mask Map count as mid height. The height pushes the painted edge out where the
  texture is high and pulls it in where it is low: **Height Strength** (new, 0 to 2, default 1) sets how far, and
  **Height Transition** (new, 0 to 1, default 0.1) how soft the hand-over is (lower is crisper). A layer never shows
  where it is not painted. Roughness still follows the plain painted mix.

- The Scene view overlay is now **Cozy Shader Scene Settings**, with two tabs: **Time** (the time of day, fog and
  ambient occlusion controls it had before) and **Terrain**. The Terrain tab has buttons that select the terrain's
  material and the terrain object together with its prefab asset; **Look** sliders that edit the terrain material
  (Height Strength, Height Transition, Ambient Boost, Roughness Bias, Color Tint); and **Layers**, one block per
  Terrain Layer with its **Size**, **Normal Scale** and **Smoothness** (edits the Terrain Layer asset). Changes can be
  undone. The terrain is the selected one, or else the active one. The open tab is remembered.

### Fixed
- Right after a Cozy bake, terrain trees showed no night lamp light until the next script reload: terrains
  with Bake Light Probes For Trees only read their per-tree probes when enabled. The baker now turns those
  terrains off and on when it finishes.
- Objects without a lightmap (terrain trees, props that are not Static) turned red after baking ambient occlusion,
  and green next to night lights: their ambient came from the light probes, which that bake fills with the packed
  occlusion (red) and night lights (green). Cozy Lighting and Cozy Foliage Lighting now give them the Cozy ambient
  (the Sky Controller's sky, equator and ground colors), like lightmapped objects. The night lights do still reach
  them: their green is read from the light probes (the new `_CozyProbeNightLights` global, which the Sky Controller
  sets to the night light color while the scene has baked light probes, and to black otherwise).
- A terrain inside a prefab instance could lose its material after baking ambient occlusion (pink terrain, often
  noticed after leaving Play mode): the bake's temporary terrain material was kept as a prefab override that saved
  as empty. The bake now records the terrain's own material back, and a terrain whose scene stored an empty material
  override while its prefab has one gets the prefab's material back when the scene opens, after scripts reload and
  after Play mode (logged; save the scene to keep it).
- **MasterShader_Terrain** now uses each Terrain Layer's **Normal Scale** (Unity's `_NormalScale0`-`_NormalScale3`,
  mixed by the painted layers). Before, the normal maps were applied at full strength and the slider did nothing.
- **MasterShader_Terrain**: the third Terrain Layer's normal map (`_Normal2`) used the terrain's own UV, stretched
  over the whole terrain, so it showed as large light and dark patches instead of following its color texture. It
  now uses the same UV as the other layers.

## [0.16.2] - 2026-12-16

### Changed
- The **Cozy Time of Day** overlay has a **Fog** section with the Sky Profile's fog **Density** (the same 0 to 1
  slider as the profile Inspector; changes are saved in the profile and can be undone).
- The overlay's icon is a cloud (`Sources/Cozy Dynamic Sky/Scripts/Editor/Icons`, with a light and a dark skin
  version).

## [0.16.1] - 2026-12-16

### Changed
- **Default Sky Profile** has a new look (sky, sun, moon, ambient, fog and clouds tuned in the test scene). Skies
  that use the Default Sky Profile change with it; copies made with New Profile keep their own values.
- The Sky Profile's **Fog Density** is a 0 to 1 slider: 0 is no fog and 1 is a density of 0.01. Only the
  Inspector changes; the profile still stores the real density, so existing profiles look the same.

## [0.16.0] - 2026-12-16

### Added
- **Cozy Night Light** component for lamps such as street lights. **Bake Ambient Occlusion** bakes their light
  into the lightmap's green channel, and the Cozy shaders show it only between the Sky Controller's new
  **Night Lights** hours (On Hour, Off Hour, Fade Hours), in its **Night Light Color**. The lamp itself is
  forced to Baked, so it costs nothing at runtime. Only static scenery (Contribute GI) receives it.
- Models imported from FBX, OBJ, Blend, DAE and other model files now get **Cozy Lit** materials instead of
  URP Lit. The base map (with tiling), base color and normal map read from the file are kept. Models imported
  before can be converted with **Tools > Shader Factory > Reimport Models as Cozy Lit**. Materials already
  extracted to .mat files are not touched.
- **Cozy Time of Day** overlay: preset buttons for 12.5% and 87.5% of the day.

### Changed
- **Cozy Surface Composite** is renamed **Cozy Lit** (`Sources/Shaders/Cozy Lit.shadergraph`, shader
  "Cozy Shaders/Cozy Lit"). The GUID and properties are the same, so existing materials keep working; code
  that called `Shader.Find("Cozy Shaders/CozySurfaceComposite")` must use the new name.
- **Create > Shader Factory > Cozy Surface Material** is now **Cozy Lit Material**.
- **MasterShader_Terrain** reads the baked lightmap like the other Cozy shaders: Cozy ambient occlusion
  (Darkness, Spread, On Sunlight) and the night lights.
- **Bake Ambient Occlusion** bakes the sky red instead of white, so the green channel is free for the night
  lights. **Bake again after updating:** with an old (white) lightmap, every static object glows in the night
  light color at night.
- The bake also lightmaps terrains (marked Contribute GI): during the bake they get URP's Terrain Lit material,
  and their own material is put back afterwards.

### Fixed
- At exactly 24:00 the sky, ambient and fog jumped back to the start of the day's gradients.
- The bake's temporary changes (sky, terrain materials, night light colors) are restored after the bake and
  are never saved with the scene, even if scripts reload or the scene is saved mid-bake.

## [0.15.0] - 2026-12-16

### Added
- **Cozy Specular** Sub Graph (`Sources/Shaders/SubGraphs/CozySpecular.shadersubgraph`): the one place where the
  specular highlight is made. Inputs **Roughness**, **Normal** (world) and **Light** (main light diffuse x shadow);
  outputs **Specular** and **Highlight**. The highlight is the GGX specular of URP Lit (energy conserving, non-metal
  F0 = 0.04): smooth surfaces give a small, very bright (HDR) highlight, rough ones a wide, dim one, like Lit.

### Changed
- **Cozy Lighting** uses Cozy Specular, so its highlight now behaves like URP Lit instead of the old Blinn-Phong
  with remaps and a fresnel boost. Additional lights still use the Cyanilux Blinn-Phong.
- **MasterShader**, **MasterShader_WithBakedLighting**, **MasterLitSubGraph** and **MasterShader_Terrain** now use
  Cozy Specular instead of their own Main Light Specular Highlights, so the same roughness looks the same on
  every Cozy shader. The highlight now follows the light colour and shadows (it used to shine in shadow).
  Material properties are unchanged; Roughness Bias still scales the highlight.
- **MasterShader_Terrain**: the per-layer Smoothness now becomes the Roughness input of Cozy Specular
  (Roughness = 1 - layer Smoothness x Roughness texture).

## [0.14.0] - 2026-12-16

### Changed
- **MasterShader_Terrain** specular comes from each Terrain Layer: its **Smoothness** (set on the Terrain Layer
  asset) is mixed by the painted layers, and the highlight is scaled by it, so a rough layer (Smoothness 0, the
  Terrain Layer default) has no shine instead of a wide, bright highlight. **Roughness** (texture) and
  **Roughness Bias** still apply on top. Without a Roughness texture the terrain is no longer fully rough
  (default is now black).
- Terrain layers without a normal map are flat (the Normal0-3 defaults are now "bump" instead of white).

## [0.13.1] - 2026-12-16

### Fixed
- **MasterShader_Terrain**: the layers' normal maps came out inverted (bumps lit from the wrong side). Unity
  Terrain meshes have no tangents, and the Tangent → World transform got Unity's default tangent, whose
  bitangent points to -Z. The shader now builds the terrain's tangent frame itself (tangent along +X,
  bitangent along +Z, matching the world XZ mapping), like URP's own terrain shader.

## [0.13.0] - 2026-12-15

### Changed
- The **Cozy Time of Day** overlay is split into two sections: **Time of Day**, with preset buttons (0%, 25%,
  Noon, 75%, 100%) above the slider, and **Ambient Occlusion**, with Darkness, Spread and the Bake button.

## [0.12.1] - 2026-12-15

### Changed
- Sky Controller **Spread** (baked ambient occlusion) goes down to -0.95: below 0 the shading pulls back tight
  into corners instead of only spreading out.

## [0.12.0] - 2026-12-15

### Added
- The **Cozy Time of Day** Scene view overlay also has the baked ambient occlusion: an **AO** darkness slider
  and the **Bake Ambient Occlusion** button (Cancel while baking, with the bake status), the same as in the
  Sky Controller Inspector.

## [0.11.0] - 2026-12-14

### Added
- Sub graphs shared by the surface shaders: **Cozy Lighting** (the Cozy light: albedo, normal, roughness,
  metallic and occlusion in, lit color out, with additional lights and fog), **Cozy Sample Layer**,
  **Cozy Height Blend**, **Cozy Object Detail** and **Cozy Gradient**.
- **Cozy Surface Composite**, a new shader for layered assets: Layer 1, Layer 2 blended by vertex color R
  along the height maps (keyword), an object bake map on UV1 (keyword), a vertical gradient and macro variation.

### Changed
- The old Cozy Surface Composite is now **Cozy Surface** (same GUID and property references, so materials
  keep their values), built from Cozy Sample Layer and Cozy Lighting.
- Texture AO (Occlusion) now darkens the ambient light too, also with a lightmap.

### Removed
- `CozyLitBehaviour` sub graph, replaced by Cozy Lighting.
## [0.10.1] - 2026-12-13

### Fixed
- The Cozy Dynamic Sky graph (and `Sub_CozyClouds`) failed to import with "JSON parse error: Invalid value"
  after git checked them out with Windows line endings: empty lists were written with a blank line inside,
  which Shader Graph reads as the end of an object. The files no longer have blank lines inside objects.

## [0.10.0] - 2026-12-13

### Added
- **Cloud Curvature** on the Sky Profile (0 to 1, default 0.05): 0 lays the clouds on a flat ceiling over the
  world, higher values bend them down toward the horizon like a dome. 0.9.0 always used a strong curve
  (about 1 on this scale), which made the sky read as a sphere. New shader global `_CozyCloudCurvature`.

### Changed
- The cloud slices now start at a slightly different height on every pixel, so they blend into a soft
  gradient instead of showing as stair steps at shallow angles (at the cost of a little grain on the edges).
- Upper slices thin out with height squared, so thick clouds get rounded tops instead of pointed spikes.

## [0.9.0] - 2026-12-13

### Added
- **Cloud Height** and **Cloud Frequency** on the Sky Profile. Height sets how high the clouds float (higher
  clouds look smaller overhead and bunch up toward the horizon); Frequency sets how many clouds fit in the
  same patch of sky. New shader globals `_CozyCloudHeight` and `_CozyCloudFrequency`.

### Changed
- Clouds now sit on curved shells around a small planet instead of a flat ceiling, so they shrink toward the
  horizon instead of stretching into streaks. Cloud Thickness is now the real height of the cloud stack.
- Cloud Height is no longer a setting on the sky material; the Sky Controller sets it from the Sky Profile.

## [0.8.0] - 2026-12-13

### Added
- Clouds are drawn in the Cozy Dynamic Sky. The new `Sub_CozyClouds` subgraph (loop in `CozyClouds.hlsl`)
  stacks cloud slices like the old layered clouds did, but the number of slices is now a setting:
  **Cloud Layers** on the Sky Profile (1 to 32, default 8; more layers look fuller and cost more).
- The sun lights the clouds: warm at sunrise and sunset, dark at night, with self-shadowing. With the sun
  behind them, thick cores go darker and thin edges glow (**Cloud Silver Lining** on the Sky Profile, default 1).
  Clouds cover the sun disc and the stars.
- New shader globals `_CozyCloudLayers` and `_CozyCloudSilverLining`; the sky now also reads `_CozySunColor`.

### Changed
- The old cloud nodes in the sky graph (which only hid the stars) are replaced by the new subgraph. The
  `Sub_LayeredClouds` subgraph stays in the package. Cloud Height on the sky material now sets the size of the
  cloud pattern (bigger = smaller clouds). Sky Profiles keep Cloud Opacity at 0 by default, so raise it to see
  the clouds.

## [0.7.1] - 2026-12-13

### Changed
- Cleaned up the Cozy Dynamic Sky graph without changing how it renders (checked with before/after renders
  at four times of day): removed 33 disconnected nodes, the unused TEST VALUE / REMAP TEST properties and
  four empty groups; grouped the cloud layers and loose nodes; added notes that explain the graph.
  A copy of the previous graph is kept in `ShaderGraph/Backup` (hidden from the shader menu).

## [0.7.0] - 2026-12-13

### Changed
- Ambient Occlusion Darkness now reads as a multiplier: 0 turns the baked occlusion off, 1 shows it as baked
  (the new default), 2 makes it twice as dark. Before, 0 meant "as baked", so a saved value now looks one step
  lighter; raise it by 1 to keep the old look. Scenes without a Sky Controller still show the occlusion as baked.

## [0.6.1] - 2026-12-13

### Changed
- When the scene has no Sky Controller, the Cozy Time of Day overlay shows a "Create Cozy Sky" button that
  runs the same setup as GameObject > Cozy Shaders > Cozy Sky.

## [0.6.0] - 2026-12-13

### Added
- Cozy Time of Day overlay in the Scene view, next to the built-in ones such as Cameras. Its slider drives
  the Sky Controller in the open scene, follows the time while it changes in Play mode, and can be undone.

## [0.5.1] - 2026-12-13

### Fixed
- Cozy Lit Behaviour (used by Cozy Surface Composite) no longer cuts a straight line through the specular
  highlight. The normal map was turned from tangent to world space as a plain direction, which ignores the
  mesh's bitangent sign, so the lighting normal flipped across UV seams. It is now transformed as a normal.

## [0.5.0] - 2026-12-13

### Added
- Baked ambient occlusion that follows the sky. "Bake Ambient Occlusion" in the Sky Controller Inspector
  bakes lightmaps under a plain white sky with no baked lights, so they hold only how much sky each spot
  sees. Nothing bounces, and the sun and moon stay Realtime.
- The button sets up what is missing first: Lighting Settings with Baked Global Illumination (non-directional
  lightmaps, Max Bounces 1 so no light reflects off coloured surfaces), Realtime sun and moon, static renderers receiving GI from Lightmaps, and Light Probe Groups
  instead of Adaptive Probe Volumes on the current URP asset. It puts the sky's ambient light back afterwards.
- **Ambient Occlusion Darkness** and **Spread** on the Sky Controller, read live by the Cozy shaders through the
  globals `_CozyAmbientOcclusionDarkness` / `_CozyAmbientOcclusionSpread` (`CozyAmbientOcclusion.hlsl` in
  `CozyLitBehaviour`). Darkness scales how far shaded spots drop below 1, so the darkest spots reach black first;
  Spread raises the occlusion to a power so the shading reaches further out from corners. Both use the lightmap's
  brightness only, so a tinted lightmap cannot turn the shade orange.
- **Ambient Occlusion On Sunlight** on the Sky Controller (0 to 1, default 1): how much the baked occlusion also
  darkens direct sunlight (global `_CozyAmbientOcclusionOnSunlight`). 0 darkens only the sky light; 1 keeps
  corners dark in full sun for a painted look.
- The occlusion multiplies the ambient light after its minimum-brightness remap, so occluded spots can reach black.
- `SkyController.HoldAmbientLight`: while true, Sky Controllers leave the ambient light alone. The bake uses it so
  the white sky stays white (and the scene does not flicker) until the bake is done.

### Changed
- `CozyLitBehaviour` (so `CozySurfaceComposite`): on lightmapped objects the ambient light is now the live
  trilight sky colour (Ambient node, picked by the surface normal) multiplied by the lightmap, so baked
  occlusion keeps the colour of the current time of day. The sky reflection is darkened by the same occlusion,
  so covered spots do not keep a grey sheen. Objects without lightmaps are unchanged.
- The Cozy Sky editor scripts moved into their own Editor-only assembly, `shaderfactory.cozyshaders.editor`.

## [0.4.0] - 2026-12-13

### Added
- Cozy Sky: one Sky Controller owns the time of day (0 to 24) and drives the sun and moon lights,
  ambient light, fog and the sky shader from it.
  - `SkyProfile` asset (Create > Cozy Shaders > Sky Profile) holds the look: zenith, horizon and ground
    colors, sun and moon, ambient light, fog, stars and clouds. Gradients run over the day.
    `Default Sky Profile` reproduces the previous sample-scene look.
  - `SkyController.SetTime(hours)` for a game clock, optional Auto Cycle for testing, and
    `SetProfile(profile, blendSeconds)` to blend between profiles.
  - Sunrise, Sunset, Night Start and Night End events (UnityEvents and C# events).
  - GameObject > Cozy Shaders > Cozy Sky sets up the controller, Sun and Moon lights, skybox and fog in
    one click, and can reuse an existing directional light as the sun.
  - Inspector with a time slider, a New Profile button, the profile's settings inline, and a warning
    with a Fix button when the scene no longer matches the controller (for example a changed skybox).
  - `Cozy Sky.prefab`.
  - Global shader values (`SkyShaderProperties`, all prefixed `_Cozy`) that other shaders can read.

### Changed
- Breaking: the Cozy Dynamic Sky shader now reads its time-dependent values as global shader values set
  by the Sky Controller, instead of material properties. Without a Sky Controller in the scene the sky
  renders black. Moved out of the material: MainLightDirection, SkyColorDay, SkyColorNight, GroundColor,
  SunColor, SunSize, SunIntensity, StarsIntensity, CloudDensity, CloudOpacity, CloudThickness,
  CloudContrast and CloudSpeedMultiplier. Shape settings (blends, exposure, cloud and star height) stay
  on the material.
- Breaking: the horizon color is no longer a gradient baked into the shader; it comes from the profile.
  The sky's day and night zenith colors are now one zenith color over the day.
- The sample scenes (Shader Sample Scene, Rain Example) use the Cozy Sky.

### Removed
- Breaking: `MainLightDirection`, `SimpleSunRotate` and `GradientFactory`. Use `SkyController`,
  `SkyProfile` and `SkyProfileDefaults`. Street-pole lights are now switched with the controller's
  Night Start and Night End events.

## [0.3.0] - 2026-12-13

### Added
- Shaders brought over from Quiet Falls, with the `QF_` prefix dropped and their
  Shader Graph menu path changed from "QuietFalls" to "Cozy Shaders":
  - `Sources/Special Shaders/Master Shader`: `MasterShader`,
    `MasterShader_WithBakedLighting` and the `MasterLitSubGraph` sub-graph.
  - `Sources/Terrain`: `MasterShader_Terrain`.
  - `Sources/Special Shaders/Water`: `WaterShader`.
  - `Sources/Special Shaders/Triplanar`: `TriplanarShader`.
  - `Sources/Special Shaders/Seamless Tiling`: the `SeamlessTriplanar` sub-graph.
- These files keep the GUIDs they had in Quiet Falls, so Quiet Falls can later
  switch to the package without breaking its materials. Until it removes its own
  copies, do not install this package in Quiet Falls: the shared GUIDs would clash.

### Changed
- `MainLightDirection` no longer rebuilds the fog and sun color gradients every
  frame, so they can be edited in the Inspector. New components get the
  defaults from `GradientFactory` in `Reset()`.
- `MainLightDirection` only overrides ambient light and the sun color when the
  new "Drive Lighting From Gradients" option is on. It is on for newly added
  components and off for components saved by older versions, which keep their
  own ambient settings. The old `horizonGradient` field is read into the fog
  gradient.

- Breaking: every script is now in the `ShaderFactory.CozyShaders` namespace
  (some were global, some in `ShaderFactory.DynamicSky`). Scenes keep working
  because components reference scripts by GUID, but code that uses these
  types needs the new `using`.
- Breaking: the assembly definition is now named `shaderfactory.cozyshaders`
  (it was `shaderfactory.dynamicsky`), with root namespace
  `ShaderFactory.CozyShaders`.
- `SimpleRotate` moved from `Sources/Scripts/Editor` to `Sources/Scripts`,
  since it is runtime code.

### Removed
- Breaking: `TriColorGradient`, which nothing used.
- Breaking: `Rotation` (in `Sources/Rain`), a duplicate of `SimpleRotate`.
  Use `SimpleRotate` instead.

### Fixed
- The "Create > Shader Factory > Cozy Surface Material" menu item looked for a
  shader named "Shader Factory/CozySurfaceComposite" and always failed. It now
  uses the real name, "Cozy Shaders/CozySurfaceComposite".
- `MainLightDirection` no longer throws when the light, curve or lists are not
  assigned, and no longer logs a warning on every enable and rotation.

## [0.2.0] - 2026-12-11

### Changed
- The package now lives in its own repository folder next to the other
  Shader Factory packages, so projects can install it from disk instead of
  keeping a copy inside `Assets`. All `.meta` files were kept, so asset GUIDs
  and scene references are unchanged.
- `displayName` is now "Cozy Shaders" (it was "Dynamic Sky").
- README explains how to install from disk and names the real
  "Create > Shader Factory > Cozy Surface Material" menu entry.

### Fixed
- `CustomMaterialMenu.cs` had `using UnityEditor;` outside its
  `#if UNITY_EDITOR` block. Because the root asmdef compiles that folder into
  the runtime assembly, player builds could fail. The using is now inside the
  block.

## [0.1.0]

- Initial package: Cozy Dynamic Sky, Cozy Surface Composite, the bundled
  Cyanilux custom lighting sub-graphs, rain example and sample scenes.
