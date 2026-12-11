# Cozy Shaders — Development Style

## Goal

Cozy Shaders is a reusable Unity package of stylized URP shaders (sky, surfaces,
lighting) from Shader Factory. It must stay independent from any one game.

## Code style

- Prefer explicit, readable C# over condensed syntax, with descriptive names.
- Comment the intent of non-obvious code, especially anything that drives shader
  properties or global render settings.
- Keep abstractions small. Do not add complexity before a concrete feature needs it.

## Package rules

- Always keep `.meta` files next to their assets. Shader Graphs, materials and
  scenes reference each other by GUID, so a missing or regenerated `.meta`
  breaks references.
- The root `shaderfactory.cozyshaders.asmdef` compiles every script in the
  package, including `Sources/Scripts/Editor`. Folders named `Editor` are not
  special inside an asmdef, so editor-only code must be wrapped in
  `#if UNITY_EDITOR` (or moved under its own Editor-only asmdef).
- `Sources/Cyanliux Custom Lighting - Self Contained` is Cyanilux's MIT-licensed
  custom lighting. Keep its LICENSE file with it.
- Do not modify game projects just to develop the package unless asked.

## Versioning

- Every change set bumps `version` in `package.json` (Semantic Versioning) and
  adds an entry to `CHANGELOG.md`. Removing or renaming a public shader,
  property, script or type is a major version.

## Verification

- Check Unity Console output after import and after entering Play mode.
- Do not claim something is tested just because it compiles.
