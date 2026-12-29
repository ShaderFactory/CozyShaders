CozyShaders is an Unity Package that contains stylized shaders for the sky, terrain, water and surfaces. :first_quarter_moon_with_face::seedling::droplet::house:

![test](https://drive.google.com/uc?id=1KKU-ssuyGFJeCtpwOEhnegwE86ZDZm8i)

## 📦 Package Name
com.shaderfactory.cozyshaders

## 💻 How to install
- In Unity, go to **Windows > Package Management > Package Manager.**
- In the Package Manager window, click the '+' (Plus) icon in to top-left corner and choose the 'Install package from git URL...'
- Insert this package's git URL and press 'Install'. Add `#` and a version tag to get that release:
  `https://github.com/ShaderFactory/CozyShaders.git#v1.6.0`
- The project must use the Universal Render Pipeline (Unity 6.2 or newer). Universal RP and Shader Graph are
  installed with the package if they are missing.

### 🏞️ Terrain Demo sample
- In the Package Manager, select **Cozy Shaders**, open the **Samples** tab and press **Import** next to
  **Terrain Demo**. Open `Assets/Samples/Cozy Shaders/<version>/Terrain Demo/Cozy Terrain Demo.unity`.
- It shows the Cozy Dynamic Sky with cloud shadows, the Cozy terrain shader with four Terrain Layers, trees
  with Cozy Foliage, Cozy Water, street lights that switch on at night and the baked sky ambient occlusion.
  Drag **Time of Day** in the Cozy Time of Day overlay to see the whole day.
- Cozy Water needs **Depth Texture** and **Opaque Texture** turned on in the URP Asset.

### Install from disk (while developing the package)
- Clone this repository anywhere outside your Unity project's `Assets` folder.
- In the Package Manager, click '+' and choose **'Install package from disk...'**, then select this repository's `package.json`.
- Edits made in the cloned folder show up in every project that installed it this way.

> **Note:** this package bundles Cyanilux's custom lighting sub-graphs with their
> original GUIDs. Do not also install `com.cyanilux.shadergraph-customlighting`
> in the same project, or the two copies will clash.

## 📝 How to use
- In the folder you want to create your material in: Right click, go to  **'Create > Shader Factory > Cozy Lit Material'**.
- This creates a material that uses the Cozy Lit shader.
- Models you import (FBX, OBJ, ...) get Cozy Lit materials automatically. To convert models imported
  before, use **Tools > Shader Factory > Reimport Models as Cozy Lit**.

### ☀️ Cozy Sky (day and night)
- Pick **GameObject > Cozy Shaders > Cozy Sky**. This adds a "Cozy Sky" object with a Sky Controller and
  Sun and Moon lights, puts the sky material in Lighting > Environment and turns on fog. If the scene
  already has a directional light, you can reuse it as the sun or turn it off.
- Or drag `Sources/Cozy Dynamic Sky/Prefabs/Cozy Sky.prefab` into the scene, then press **Fix** in its Inspector.
- Drag the **Time of Day** slider in the Inspector to preview the whole day in Edit mode.
- The **Cozy Time of Day** overlay puts the same slider in the Scene view, next to Cameras. Show or hide it
  from the Scene view's Overlays menu (the ` key).
- The look lives in a **Sky Profile** asset (sky, horizon, sun, moon, ambient light, fog, stars and clouds).
  Press **New Profile** to make your own copy, then edit it right in the controller's Inspector.
- The sun and the moon are sprites, with a large glow drawn by the shader. Set your own images in the Sky Profile.
- From code: `skyController.SetTime(hours)` from your game clock, and
  `skyController.SetProfile(otherProfile, blendSeconds)` to blend to another look. Turn on **Auto Cycle**
  to let the day run by itself while testing.
- Sunrise, Sunset, Night Start and Night End events (in the Inspector and as C# events) let things like
  street lights switch on and off.
- **Baked ambient occlusion:** mark the scenery Static and press **Bake Ambient Occlusion** in the Sky
  Controller Inspector. It bakes lightmaps that hold only how much sky each spot sees; the Cozy shaders
  tint them with the sky at the current time, and nothing bounces. Meshes need lightmap UVs (Generate
  Lightmap UVs in the model import settings). Bake again after moving static objects.
- **Night lights:** add **Cozy Night Light** to a lamp (such as a street light). The AO bake also bakes its
  light, and the Cozy shaders show it only between the Sky Controller's Night Lights hours, in its Night
  Light Color. It costs nothing at runtime.
- Other shaders can follow the sky by reading the global values in `SkyShaderProperties`
  (for example `_CozyTimeOfDay`, `_CozyDaylight`, `_CozySunDirection`, `_CozyFogColor`).

For a list of what each option does, refer to the 'Shaders Included' section below:

## 🎨 Shaders Included (Scripts)
Here is a list with brief descriptions of the shaders.

| Name                      | Status             | Description                                                              |
| ------------------------- | ------------------ | ----------------------------------------------------------------------   |
| Cozy Lit                  | Included           | The default shader for opaque surfaces (imported models get it)          |
| Cozy Asset                | Included           | Layered assets: two layers blended by vertex color, optional bake map    |
| Cozy Foliage              | Included           | Soft, fluffy tree crowns with cut-out leaves and wind                    |
| Cozy Water                | Included           | Water that reflects the Cozy sky, with depth tint (Beer-Lambert)         |
| Cozy Dynamic Sky          | Included           | Stylized Sky with day and night cycle                                    |                   
| Master Shader             | Included           | Stylized lit shader built on the bundled Cyanilux custom lighting        |
| Master Shader (Baked)     | Included           | Master Shader variant that supports baked lighting                       |
| Terrain Shader            | Included (WIP)     | Master Shader look for terrain, with seamless triplanar tiling           |
| Water Shader              | Included           | Stylized water surface                                                   |
| Triplanar Shader          | Included           | Triplanar mapping without UVs, handy for prototyping grids               |
| Cozy Skin Shader          | Work in Progress   | Surface shader with fleshy look and support for freckles layers and more |

## Roadmap

- **Replace the bundled Cyanilux Custom Lighting with our own graphs and code.** It was copied in from
  GitHub because Unity packages cannot depend on Git packages. These Cozy graphs still use its sub-graphs:
  - `CozyLitBehaviour` (and the numbered copies): Main Light Diffuse, Main Light Shadows, Main Light
    Specular Highlights, Mix Fog, Sample Shadowmask.
  - `Cozy Lit`: Additional Lights.
  - `MasterLitSubGraph`, `MasterShader`, `MasterShader_WithBakedLighting`, `MasterShader_Terrain`: Main Light,
    Main Light Diffuse, Main Light Shadows, Main Light Specular Highlights, Mix Fog, Ambient SampleSH.

  Once nothing references it, remove `Sources/Cyanliux Custom Lighting - Self Contained`.
