#ifndef COZY_WATER_INCLUDED
#define COZY_WATER_INCLUDED

// Sky values the Sky Controller sets every frame (see SkyShaderProperties.cs). They are globals, not
// material properties, so every Cozy Water material follows the sky without being touched.
float3 _CozyZenithColor;
float3 _CozyHorizonColor;
float3 _CozyGroundColor;
float _CozySkyZenithBlend;
float _CozySkyHorizonBlend;
float _CozySkyNadirBlend;
float _CozySkyExposure;
float4 _CozySunDirection;
float4 _CozySunDiscColor;
float _CozySunSize;
float _CozySunDiscIntensity;

// The Cozy Dynamic Sky's color gradient for one direction, without its sun, stars and clouds.
// It is the same math as the sky shader: the zenith color fades in towards straight up, the ground
// color towards straight down, and the horizon color sits around the horizon line.
float3 CozySkyGradient(float3 direction)
{
    #if defined(SHADERGRAPH_PREVIEW)
        // The graph preview has no Sky Controller: show a plain day sky so the node is readable.
        float3 zenithColor = float3(0.35, 0.6, 1.0);
        float3 horizonColor = float3(0.75, 0.85, 1.0);
        float3 groundColor = float3(0.3, 0.3, 0.3);
        float zenithBlend = 1.0;
        float horizonBlend = 6.0;
        float nadirBlend = 1.0;
        float exposure = 1.0;
    #else
        float3 zenithColor = _CozyZenithColor;
        float3 horizonColor = _CozyHorizonColor;
        float3 groundColor = _CozyGroundColor;
        // A scene without a Sky Controller leaves these at 0: fall back to the sky material's defaults.
        float zenithBlend = _CozySkyZenithBlend > 0.0 ? _CozySkyZenithBlend : 1.0;
        float horizonBlend = _CozySkyHorizonBlend > 0.0 ? _CozySkyHorizonBlend : 6.0;
        float nadirBlend = _CozySkyNadirBlend > 0.0 ? _CozySkyNadirBlend : 1.0;
        float exposure = _CozySkyExposure > 0.0 ? _CozySkyExposure : 1.0;
    #endif

    float upwards = saturate(direction.y);
    float downwards = saturate(-direction.y);

    float zenithWeight = pow(upwards, zenithBlend);
    float horizonWeight = pow(saturate(1.0 - (upwards + downwards)), horizonBlend);
    float groundWeight = pow(downwards, nadirBlend);

    return (zenithColor * zenithWeight + horizonColor * horizonWeight + groundColor * groundWeight) * exposure;
}

// The sun disc as the Cozy Dynamic Sky draws it, seen in one direction: a disc of the same
// size, color and HDR intensity with a soft edge, sinking behind the horizon. The glow of the sprite is left out.
float3 CozySunDisc(float3 direction)
{
    #if defined(SHADERGRAPH_PREVIEW)
        float3 towardsSun = normalize(float3(0.3, 0.5, 0.8));
        float3 discColor = float3(1.0, 0.95, 0.85);
        float sunSize = 0.05;
        float discIntensity = 50.0;
    #else
        // _CozySunDirection is the direction the sunlight travels; the sun itself is the other way.
        float3 towardsSun = -normalize(_CozySunDirection.xyz);
        float3 discColor = _CozySunDiscColor.rgb;
        float sunSize = _CozySunSize;
        float discIntensity = _CozySunDiscIntensity;
    #endif

    // Angle in radians between the direction and the sun; inside the disc when it is under the sun size.
    float angleToSun = acos(clamp(dot(normalize(direction), towardsSun), -1.0, 1.0));
    // As bright as this it looks close to white, like the sprite in the sky (CozySkySprites.hlsl).
    discColor = lerp(discColor, max(discColor.r, max(discColor.g, discColor.b)), 0.45);
    float insideDisc = 1.0 - smoothstep(sunSize * 0.86, sunSize * 1.1, angleToSun);
    float horizonFade = smoothstep(-0.02, 0.02, direction.y);
    return discColor * discIntensity * insideDisc * horizonFade;
}

// Schlick's approximation of the Fresnel effect: how much light a surface reflects at this viewing angle.
// Water reflects about 2% looking straight down (F0 = 0.02) and nearly everything at a grazing angle.
float CozyWaterFresnel(float3 towardsCamera, float3 normal)
{
    const float waterF0 = 0.02;
    float cosine = saturate(dot(normal, towardsCamera));
    float grazing = 1.0 - cosine;
    float grazing5 = grazing * grazing * grazing * grazing * grazing;
    return waterF0 + (1.0 - waterF0) * grazing5;
}

// Mirrors the view ray on the water surface and looks the reflected direction up in the sky: the sky
// gradient plus the sun disc, weighted by the Fresnel effect. The water itself is black for now, so this
// is all the light that leaves the surface; the refracted water body will be added under it later.
// Looking straight down, the ray bounces straight up (zenith) and the Fresnel is lowest; at a grazing angle
// it bounces almost flat (horizon) and the Fresnel is highest, which is how a real lake reflects the sky.
// ViewDirection: world space, from the surface towards the camera. Normal: world space surface normal.
// Fresnel: the reflected share, for the composite to dim the water body by the rest (1 - Fresnel).
void CozySkyReflection_float(float3 ViewDirection, float3 Normal, out float3 Reflection, out float Fresnel)
{
    float3 towardsCamera = normalize(ViewDirection);
    float3 normal = normalize(Normal);
    float3 reflected = reflect(-towardsCamera, normal);
    float3 skyLight = CozySkyGradient(reflected) + CozySunDisc(reflected);
    Fresnel = CozyWaterFresnel(towardsCamera, normal);
    Reflection = skyLight * Fresnel;
}

// ---------------------------------------------------------------------------------------------- Water body

// The scene behind the water: URP's camera depth and opaque textures (Depth Texture and Opaque Texture
// must be on in the URP Asset). The graph preview has neither.
#if !defined(SHADERGRAPH_PREVIEW)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#endif

// What the camera sees through the water, before the water's own color is added.
// The ray from the camera enters the water at this pixel and travels on to the ground behind it; the
// longer that path, the more of the ground's light the water swallows (Beer-Lambert absorption). Water
// swallows red first, then green, so a shallow ground looks tinted and deep water fades to the water color.
//
// ScreenPosition: Screen Position node, Default mode. PositionWS, Normal: world space.
// ShallowColor: color of shallow water, also the tint the ground takes on through the water.
// DeepColor: color of deep water. DepthGradient: meters of depth over which shallow turns into deep.
// Visibility: meters through the water at which the ground has all but disappeared.
// RefractionStrength: how far a tilted surface (normal maps, later) bends the view of the ground.
//
// Transmitted: the ground's light that gets through. ScatterWeight: per channel, how much of the water's
// own color replaces it (1 minus the transmittance). WaterColor: the water's color at this depth, to be lit.
void CozyWaterBody_float(float4 ScreenPosition, float3 PositionWS, float3 Normal,
    float4 ShallowColor, float4 DeepColor, float DepthGradient, float Visibility, float RefractionStrength,
    out float3 Transmitted, out float3 ScatterWeight, out float3 WaterColor)
{
    #if defined(SHADERGRAPH_PREVIEW)
        // The graph preview has no camera textures or URP camera helpers: show sand under 2 m of water.
        float pathLength = 2.0;
        float verticalDepth = 2.0;
        float3 groundColor = float3(0.6, 0.55, 0.45);
    #else
        float3 cameraPosition = GetCameraPositionWS();
        float surfaceEyeDepth = -TransformWorldToView(PositionWS).z;
        float2 screenUV = ScreenPosition.xy;

        // A tilted surface bends the ray: look up the ground a little to the side. Flat water bends nothing.
        // Where the bent look-up lands on something in front of the water, use the straight one instead,
        // so objects above the water do not smear into it.
        float2 tilt = Normal.xz * RefractionStrength;
        float2 refractedUV = screenUV + tilt;
        float refractedDepth = LinearEyeDepth(SampleSceneDepth(refractedUV), _ZBufferParams);
        float2 groundUV = refractedDepth > surfaceEyeDepth ? refractedUV : screenUV;
        float groundEyeDepth = LinearEyeDepth(SampleSceneDepth(groundUV), _ZBufferParams);
        float3 groundColor = SampleSceneColor(groundUV);

        // Rebuild the ground's position along the camera ray: same direction, longer by the depth ratio.
        float depthRatio = max(groundEyeDepth, surfaceEyeDepth) / max(surfaceEyeDepth, 0.0001);
        float3 groundPosition = cameraPosition + (PositionWS - cameraPosition) * depthRatio;
        float pathLength = distance(groundPosition, PositionWS);
        float verticalDepth = max(PositionWS.y - groundPosition.y, 0.0);
    #endif

    // Absorption per channel: the channels the shallow color has little of are swallowed fastest. Over the
    // Visibility distance the darkest channel drops to about 5%.
    float3 absorption = (1.05 - saturate(ShallowColor.rgb)) * (3.0 / max(Visibility, 0.01));
    float3 transmittance = exp(-absorption * pathLength);

    float depthBlend = smoothstep(0.0, 1.0, saturate(verticalDepth / max(DepthGradient, 0.01)));

    Transmitted = groundColor * transmittance;
    ScatterWeight = 1.0 - transmittance;
    WaterColor = lerp(ShallowColor.rgb, DeepColor.rgb, depthBlend);
}

void CozyWaterBody_half(half4 ScreenPosition, half3 PositionWS, half3 Normal,
    half4 ShallowColor, half4 DeepColor, half DepthGradient, half Visibility, half RefractionStrength,
    out half3 Transmitted, out half3 ScatterWeight, out half3 WaterColor)
{
    float3 transmitted, scatterWeight, waterColor;
    CozyWaterBody_float(ScreenPosition, PositionWS, Normal, ShallowColor, DeepColor, DepthGradient, Visibility,
        RefractionStrength, transmitted, scatterWeight, waterColor);
    Transmitted = transmitted;
    ScatterWeight = scatterWeight;
    WaterColor = waterColor;
}

// Puts the water together: the ground seen through it, the lit water color where the ground is swallowed,
// and the sky reflection on top. Light the surface reflects does not enter the water, so the water body is
// dimmed by 1 - Fresnel: at a grazing angle the reflection takes over, looking down the water shows through.
// Leave Reflection and Fresnel unconnected (0) for the water body alone.
void CozyWaterComposite_float(float3 Transmitted, float3 ScatterWeight, float3 LitWaterColor, float3 Reflection,
    float Fresnel, out float3 Color)
{
    float3 waterBody = Transmitted + LitWaterColor * ScatterWeight;
    Color = waterBody * (1.0 - saturate(Fresnel)) + Reflection;
}

void CozyWaterComposite_half(half3 Transmitted, half3 ScatterWeight, half3 LitWaterColor, half3 Reflection,
    half Fresnel, out half3 Color)
{
    float3 color;
    CozyWaterComposite_float(Transmitted, ScatterWeight, LitWaterColor, Reflection, Fresnel, color);
    Color = color;
}

void CozySkyReflection_half(half3 ViewDirection, half3 Normal, out half3 Reflection, out half Fresnel)
{
    float3 reflection;
    float fresnel;
    CozySkyReflection_float(ViewDirection, Normal, reflection, fresnel);
    Reflection = reflection;
    Fresnel = fresnel;
}

#endif
