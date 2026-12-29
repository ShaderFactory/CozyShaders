#ifndef COZY_TERRAIN_TRIPLANAR_INCLUDED
#define COZY_TERRAIN_TRIPLANAR_INCLUDED

// Triplanar mapping for MasterShader_Terrain's four Terrain Layers.
//
// Each layer is projected from three directions and the three are blended by the slope of the surface:
//   from above      flat ground. Uses TopUV, the terrain UV with the noise variation (Seamless Triplanar
//                   subgraph) that hides the repetition.
//   from the sides  slopes and cliffs, one projection along X and one along Z. The texture's "up" is always
//                   world up and its "right" follows the wall, so rocks are never upside down, sideways or
//                   mirrored, and walls are no longer stretched by the top-down projection.
//
// Texture size: each layer repeats every "Size" meters, the Size set on its Terrain Layer asset in Unity.
// Unity hands it to the shader as _SplatN_ST (xy = terrain size / layer size, zw = offset), which reaches
// this file as SplatN.scaleTranslate ("Use Tiling and Offset" is on for the _SplatN properties). The normal
// map of a layer uses the same size as its color.
//
// The side projections use the same texels per meter as the top one, and line up with it. On a Unity Terrain
// the UV is the object-space position divided by the terrain size (UV = positionOS.xz / size), so
// UV / positionOS gives 1 / size exactly, per pixel and without noise, without the shader having to know the
// terrain's size. (Screen-space derivatives were tried first: their float error, multiplied by positions of
// hundreds of meters, scrambled the side UVs into pixel noise.)

// How quickly the projections hand over to each other as the slope changes. Higher = narrower blend bands
// (with a wide band, diagonal walls showed two projections on top of each other).
#define COZY_TERRAIN_TRIPLANAR_SHARPNESS 16.0

struct CozyTriplanarFrame
{
    float2 topUV;          // TopUV with _Tiling taken out: 0..1 across the terrain, plus the noise variation
    float2 sideXMeters;    // projection along X (faces pointing +X or -X), in meters
    float2 sideZMeters;    // projection along Z (faces pointing +Z or -Z), in meters
    float inverseSize;     // 1 / terrain size in meters
    float3 weights;        // x = side X, y = top, z = side Z; they add up to 1
    float signX;           // which way the X face points (+1 or -1), to keep the texture from mirroring
    float signZ;
};

// The UVs of one layer: the frame's projections scaled to that layer's Size.
struct CozyTriplanarLayerUV
{
    float2 top;
    float2 sideX;
    float2 sideZ;
};

CozyTriplanarFrame CozyTriplanarSetup(float3 positionOS, float3 normalWS, float2 terrainUV, float2 topUV, float tiling)
{
    CozyTriplanarFrame frame;

    // 1 / terrain size (see the comment at the top of the file). Summing both axes keeps it defined
    // everywhere except the terrain's very first corner, where both are 0.
    frame.inverseSize = (terrainUV.x + terrainUV.y) / max(positionOS.x + positionOS.z, 1e-4);

    // The incoming top UV applies _Tiling twice (once inside the Seamless Triplanar subgraph and once in the
    // Tiling And Offset node after it). Dividing it back out leaves the layer's own Size in charge; _Tiling
    // then only sets how large the noise variation pattern is.
    frame.topUV = topUV / max(tiling * tiling, 1e-4);

    // Right on a +X face (seen from outside) is +Z, on a -X face -Z; on a +Z face it is -X, on a -Z face +X.
    // Unity terrains cannot be rotated, so object-space axes are world axes.
    frame.signX = normalWS.x >= 0.0 ? 1.0 : -1.0;
    frame.signZ = normalWS.z >= 0.0 ? 1.0 : -1.0;
    frame.sideXMeters = float2(positionOS.z * frame.signX, positionOS.y);
    frame.sideZMeters = float2(-positionOS.x * frame.signZ, positionOS.y);

    float3 blend = pow(abs(normalWS), COZY_TERRAIN_TRIPLANAR_SHARPNESS);
    frame.weights = blend / max(blend.x + blend.y + blend.z, 1e-5);
    return frame;
}

// scaleTranslate: the layer's _SplatN_ST. xy = how many times the layer repeats across the terrain.
CozyTriplanarLayerUV CozyTriplanarLayerUVs(CozyTriplanarFrame frame, float4 scaleTranslate)
{
    CozyTriplanarLayerUV uv;
    uv.top = frame.topUV * scaleTranslate.xy + scaleTranslate.zw;
    // Repeats per meter. The sides use the layer's X size for both directions (Terrain Layer sizes are square
    // in practice, and the Quiet Falls importer creates them square).
    float repeatsPerMeter = scaleTranslate.x * frame.inverseSize;
    uv.sideX = frame.sideXMeters * repeatsPerMeter;
    uv.sideZ = frame.sideZMeters * repeatsPerMeter;
    return uv;
}

float4 CozyTriplanarColor(UnityTexture2D tex, SamplerState samplerLayers, CozyTriplanarFrame frame, CozyTriplanarLayerUV uv)
{
    float4 sideX = SAMPLE_TEXTURE2D(tex.tex, samplerLayers, uv.sideX);
    float4 top = SAMPLE_TEXTURE2D(tex.tex, samplerLayers, uv.top);
    float4 sideZ = SAMPLE_TEXTURE2D(tex.tex, samplerLayers, uv.sideZ);
    return sideX * frame.weights.x + top * frame.weights.y + sideZ * frame.weights.z;
}

// World-space normal of one layer: each projection's tangent-space normal is put in that projection's own
// frame (its texture right and up), then the three are blended like the color.
float3 CozyTriplanarNormal(UnityTexture2D tex, SamplerState samplerLayers, CozyTriplanarFrame frame, CozyTriplanarLayerUV uv, float3 normalWS, float scale)
{
    float3 tangentX = UnpackNormalScale(SAMPLE_TEXTURE2D(tex.tex, samplerLayers, uv.sideX), scale);
    float3 tangentTop = UnpackNormalScale(SAMPLE_TEXTURE2D(tex.tex, samplerLayers, uv.top), scale);
    float3 tangentZ = UnpackNormalScale(SAMPLE_TEXTURE2D(tex.tex, samplerLayers, uv.sideZ), scale);

    float3 up = float3(0.0, 1.0, 0.0);
    float3 worldX = tangentX.x * float3(0.0, 0.0, frame.signX) + tangentX.y * up + tangentX.z * normalWS;
    float3 worldZ = tangentZ.x * float3(-frame.signZ, 0.0, 0.0) + tangentZ.y * up + tangentZ.z * normalWS;

    // Top projection: Unity Terrain meshes have no tangents. The terrain UV runs along world X (U) and Z (V),
    // so the tangent follows +X and the bitangent +Z along the surface, like URP's own terrain shader.
    float3 topTangent = cross(normalWS, float3(0.0, 0.0, 1.0));
    topTangent = dot(topTangent, topTangent) > 1e-6 ? normalize(topTangent) : float3(1.0, 0.0, 0.0);
    float3 topBitangent = cross(topTangent, normalWS);
    float3 worldTop = tangentTop.x * topTangent + tangentTop.y * topBitangent + tangentTop.z * normalWS;

    return worldX * frame.weights.x + worldTop * frame.weights.y + worldZ * frame.weights.z;
}

// Height of one layer, from its Mask Map's blue channel (Unity's Terrain Layer convention: a plain grayscale
// height map works too, since all its channels are equal). A layer without a Mask Map counts as mid height.
float CozyTriplanarHeight(UnityTexture2D mask, SamplerState samplerLayers, float hasMask, CozyTriplanarFrame frame, CozyTriplanarLayerUV uv)
{
    float sideX = SAMPLE_TEXTURE2D(mask.tex, samplerLayers, uv.sideX).b;
    float top = SAMPLE_TEXTURE2D(mask.tex, samplerLayers, uv.top).b;
    float sideZ = SAMPLE_TEXTURE2D(mask.tex, samplerLayers, uv.sideZ).b;
    float height = sideX * frame.weights.x + top * frame.weights.y + sideZ * frame.weights.z;
    return lerp(0.5, height, saturate(hasMask));
}

// Height blend: where layers are painted over each other, the higher parts of each texture win (rocks poke
// through the grass, grass settles between them) instead of the two fading into each other.
//
// Each layer scores its painted weight plus its height (centered on mid height) times strength, and the
// highest score wins. So the height pushes the painted edge out where the texture is high and pulls it in
// where it is low: with strength 1 the edge moves across a quarter of a soft brush stroke on each side, with 2
// across all of it. (URP's own terrain multiplies height by weight instead, which barely moves a soft edge.)
// transition = how soft the hand-over between the winner and the others is: small = crisp edges.
// A layer that is not painted at a pixel never shows there, however high its texture is.
float4 CozyTerrainHeightBlend(float4 control, float4 heights, float transition, float strength)
{
    float4 painted = saturate(control * 50.0);
    float4 score = control + strength * (heights - 0.5);
    // Unpainted layers drop out of the contest.
    score = lerp(-1e4, score, painted);
    float maxScore = max(max(score.r, score.g), max(score.b, score.a));
    float4 weighted = max(0.0, score - maxScore + max(transition, 1e-4)) * painted;
    float total = weighted.r + weighted.g + weighted.b + weighted.a;
    // Nothing painted: keep the (all zero) control as it is.
    return total > 1e-5 ? weighted / total : control;
}

// Control: the painted weight of each layer (the terrain's splatmap). NS0-NS3: each Terrain Layer's Normal Scale.
// Mask0-Mask3 / HasMask0-HasMask3: each Terrain Layer's Mask Map and whether it has one (heights for the blend).
void CozyTerrainTriplanar_float(
    UnityTexture2D Splat0, UnityTexture2D Splat1, UnityTexture2D Splat2, UnityTexture2D Splat3,
    UnityTexture2D Normal0, UnityTexture2D Normal1, UnityTexture2D Normal2, UnityTexture2D Normal3,
    float4 Control, float2 TopUV, float2 TerrainUV, float Tiling, float3 PositionOS, float3 NormalWS,
    float NS0, float NS1, float NS2, float NS3,
    UnityTexture2D Mask0, UnityTexture2D Mask1, UnityTexture2D Mask2, UnityTexture2D Mask3,
    float HasMask0, float HasMask1, float HasMask2, float HasMask3, float HeightTransition, float HeightStrength,
    out float4 Albedo, out float3 Normal)
{
    // One sampler for every layer texture (color, normal and height), like Unity's own terrain shader: with one
    // per texture the shader went over Direct3D 11's limit of 16 samplers.
    SamplerState samplerLayers = Splat0.samplerstate;

    float3 surfaceNormal = normalize(NormalWS);
    CozyTriplanarFrame frame = CozyTriplanarSetup(PositionOS, surfaceNormal, TerrainUV, TopUV, Tiling);

    // Each layer's size comes from its color texture's _SplatN_ST, for the color, normal and height alike.
    CozyTriplanarLayerUV uv0 = CozyTriplanarLayerUVs(frame, Splat0.scaleTranslate);
    CozyTriplanarLayerUV uv1 = CozyTriplanarLayerUVs(frame, Splat1.scaleTranslate);
    CozyTriplanarLayerUV uv2 = CozyTriplanarLayerUVs(frame, Splat2.scaleTranslate);
    CozyTriplanarLayerUV uv3 = CozyTriplanarLayerUVs(frame, Splat3.scaleTranslate);

    float4 heights = float4(
        CozyTriplanarHeight(Mask0, samplerLayers, HasMask0, frame, uv0),
        CozyTriplanarHeight(Mask1, samplerLayers, HasMask1, frame, uv1),
        CozyTriplanarHeight(Mask2, samplerLayers, HasMask2, frame, uv2),
        CozyTriplanarHeight(Mask3, samplerLayers, HasMask3, frame, uv3));
    Control = CozyTerrainHeightBlend(Control, heights, HeightTransition, HeightStrength);

    Albedo = CozyTriplanarColor(Splat0, samplerLayers, frame, uv0) * Control.r
           + CozyTriplanarColor(Splat1, samplerLayers, frame, uv1) * Control.g
           + CozyTriplanarColor(Splat2, samplerLayers, frame, uv2) * Control.b
           + CozyTriplanarColor(Splat3, samplerLayers, frame, uv3) * Control.a;

    float3 normal = CozyTriplanarNormal(Normal0, samplerLayers, frame, uv0, surfaceNormal, NS0) * Control.r
                  + CozyTriplanarNormal(Normal1, samplerLayers, frame, uv1, surfaceNormal, NS1) * Control.g
                  + CozyTriplanarNormal(Normal2, samplerLayers, frame, uv2, surfaceNormal, NS2) * Control.b
                  + CozyTriplanarNormal(Normal3, samplerLayers, frame, uv3, surfaceNormal, NS3) * Control.a;
    // Where nothing is painted (all weights 0) keep the surface normal.
    Normal = dot(normal, normal) > 1e-8 ? normalize(normal) : surfaceNormal;
}

void CozyTerrainTriplanar_half(
    UnityTexture2D Splat0, UnityTexture2D Splat1, UnityTexture2D Splat2, UnityTexture2D Splat3,
    UnityTexture2D Normal0, UnityTexture2D Normal1, UnityTexture2D Normal2, UnityTexture2D Normal3,
    half4 Control, half2 TopUV, half2 TerrainUV, half Tiling, half3 PositionOS, half3 NormalWS,
    half NS0, half NS1, half NS2, half NS3,
    UnityTexture2D Mask0, UnityTexture2D Mask1, UnityTexture2D Mask2, UnityTexture2D Mask3,
    half HasMask0, half HasMask1, half HasMask2, half HasMask3, half HeightTransition, half HeightStrength,
    out half4 Albedo, out half3 Normal)
{
    float4 albedo;
    float3 normal;
    CozyTerrainTriplanar_float(Splat0, Splat1, Splat2, Splat3, Normal0, Normal1, Normal2, Normal3,
        Control, TopUV, TerrainUV, Tiling, PositionOS, NormalWS, NS0, NS1, NS2, NS3,
        Mask0, Mask1, Mask2, Mask3, HasMask0, HasMask1, HasMask2, HasMask3, HeightTransition, HeightStrength, albedo, normal);
    Albedo = (half4)albedo;
    Normal = (half3)normal;
}

#endif
