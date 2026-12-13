CozyShaders is an Unity Package that contains stylized shaders for the sky, terrain, water and surfaces. :first_quarter_moon_with_face::seedling::droplet::house:

![test](https://drive.google.com/uc?id=1KKU-ssuyGFJeCtpwOEhnegwE86ZDZm8i)

## 📦 Package Name
com.shaderfactory.cozyshaders

## 💻 How to install
- In Unity, go to **Windows > Package Management > Package Manager.**
- In the Package Manager window, click the '+' (Plus) icon in to top-left corner and choose the 'Install package from git URL...'
- Insert this package's git URL (https://github.com/ShaderFactory/CozyShaders.git) and press 'Install'.

### Install from disk (while developing the package)
- Clone this repository anywhere outside your Unity project's `Assets` folder.
- In the Package Manager, click '+' and choose **'Install package from disk...'**, then select this repository's `package.json`.
- Edits made in the cloned folder show up in every project that installed it this way.

> **Note:** this package bundles Cyanilux's custom lighting sub-graphs with their
> original GUIDs. Do not also install `com.cyanilux.shadergraph-customlighting`
> in the same project, or the two copies will clash.

## 📝 How to use
- In the folder you want to create your material in: Right click, go to  **'Create > Shader Factory > Cozy Surface Material'**.
- This creates a material that uses the Cozy Surface Composite shader.

### ☀️ Cozy Sky (day and night)
- Pick **GameObject > Cozy Shaders > Cozy Sky**. This adds a "Cozy Sky" object with a Sky Controller and
  Sun and Moon lights, puts the sky material in Lighting > Environment and turns on fog. If the scene
  already has a directional light, you can reuse it as the sun or turn it off.
- Or drag `Sources/Cozy Dynamic Sky/Prefabs/Cozy Sky.prefab` into the scene, then press **Fix** in its Inspector.
- Drag the **Time of Day** slider in the Inspector to preview the whole day in Edit mode.
- The look lives in a **Sky Profile** asset (sky, horizon, sun, moon, ambient light, fog, stars and clouds).
  Press **New Profile** to make your own copy, then edit it right in the controller's Inspector.
- From code: `skyController.SetTime(hours)` from your game clock, and
  `skyController.SetProfile(otherProfile, blendSeconds)` to blend to another look. Turn on **Auto Cycle**
  to let the day run by itself while testing.
- Sunrise, Sunset, Night Start and Night End events (in the Inspector and as C# events) let things like
  street lights switch on and off.
- **Baked lighting by time of day:** press **Bake Time of Day** in the Sky Controller Inspector. It sets up
  Adaptive Probe Volumes and bakes one Lighting Scenario per listed hour (Night, Morning, Afternoon,
  Sunset by default). The controller then blends the two scenarios around the current time; the direct
  sun stays realtime. Untick a quality level (for example Mobile) to keep it on ambient light only.
- Other shaders can follow the sky by reading the global values in `SkyShaderProperties`
  (for example `_CozyTimeOfDay`, `_CozyDaylight`, `_CozySunDirection`, `_CozyFogColor`).

For a list of what each option does, refer to the 'Shaders Included' section below:

## 🎨 Shaders Included (Scripts)
Here is a list with brief descriptions of the shaders.

| Name                      | Status             | Description                                                              |
| ------------------------- | ------------------ | ----------------------------------------------------------------------   |
| Cozy Surface Shader       | Included           | Should be used as a default shader for opaque surfaces                   |
| Cozy Dynamic Sky          | Included           | Stylized Sky with day and night cycle                                    |                   
| Master Shader             | Included           | Stylized lit shader built on the bundled Cyanilux custom lighting        |
| Master Shader (Baked)     | Included           | Master Shader variant that supports baked lighting                       |
| Terrain Shader            | Included (WIP)     | Master Shader look for terrain, with seamless triplanar tiling           |
| Water Shader              | Included           | Stylized water surface                                                   |
| Triplanar Shader          | Included           | Triplanar mapping without UVs, handy for prototyping grids               |
| Cozy Skin Shader          | Work in Progress   | Surface shader with fleshy look and support for freckles layers and more |
