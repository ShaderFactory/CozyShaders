# Changelog

All notable changes to Cozy Shaders are recorded here. The package follows
[Semantic Versioning](https://semver.org/).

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
