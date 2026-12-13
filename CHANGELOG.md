# Changelog

All notable changes to Cozy Shaders are recorded here. The package follows
[Semantic Versioning](https://semver.org/).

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
