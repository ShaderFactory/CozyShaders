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

## 📝 How to use
- In the folder you want to create your material in: Right click, go to  **'Create > Shader Factory > Cozy Surface Material'**.
- This creates a material that uses the Cozy Surface Composite shader.

For a list of what each option does, refer to the 'Shaders Included' section below:

## 🎨 Shaders Included (Scripts)
Here is a list with brief descriptions of the shaders.

| Name                      | Status             | Description                                                              |
| ------------------------- | ------------------ | ----------------------------------------------------------------------   |
| Cozy Surface Shader       | Included           | Should be used as a default shader for opaque surfaces                   |
| Cozy Dynamic Sky          | Included           | Stylized Sky with day and night cycle                                    |                   
| Cozy Skin Shader          | Work in Progress   | Surface shader with fleshy look and support for freckles layers and more |
| Cozy Terrain Shader       | Work in Progress   | Terrain shader with built-in season change parameters                    |
