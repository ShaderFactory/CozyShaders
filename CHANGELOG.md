# Changelog

All notable changes to Cozy Shaders are recorded here. The package follows
[Semantic Versioning](https://semver.org/).

## [0.5.0] - 2026-12-13

### Added
- Baked lighting by time of day with Adaptive Probe Volumes. The Sky Controller lists Lighting Scenarios
  with the hour each one is baked at (default: Night 00:00, Morning 07:00, Afternoon 13:00, Sunset 18:00)
  and blends the two around the current time with `BlendLightingScenario`, at most every
  "Baked Lighting Update Interval" seconds in Play mode. The direct sun and moon stay realtime.
- "Bake Time of Day" button in the Sky Controller Inspector. It sets up what is missing (Adaptive Probe
  Volumes with scenario blending on the current quality level's URP asset, a global Adaptive Probe Volume,
  Lighting Settings with Baked Indirect mixed lighting, Mixed sun and moon lights, a Baking Set with the
  scenarios), then bakes each scenario with the sky set to its hour.
- Per-platform choice: the Inspector lists every quality level with a toggle for baked lighting. Levels
  without it (for example Mobile) keep the Sky Profile's ambient light, as before.
- `BakedLightingTime`, `SkyController.UpdateBakedLighting`, `SkyController.BakedLightingAvailable`.

### Changed
- The package assembly now references `Unity.RenderPipelines.Core.Runtime`.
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
