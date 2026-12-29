// Cozy Foliage: the vertex and surface functions of the Cozy Foliage shader.
//
// The "fluffy" tree look comes from leaf cards (small alpha-cut quads) whose normals all point away
// from the center of their crown, so the whole crown is lit like one soft ball instead of hundreds of
// flat cards. The tree creator in Blender bakes those normals into the mesh; Spherize can also push
// the normals towards the crown center here, to tune the look without exporting again.
//
// Vertex colors written by the tree creator:
//   R: how much the vertex sways in the wind (0 at the trunk base, 1 at the tips of the leaves).
//   G: ambient occlusion inside the crown (1 is fully lit, 0 is fully occluded).

#ifndef COZY_FOLIAGE_INCLUDED
#define COZY_FOLIAGE_INCLUDED

// Moves the vertex in the wind and bends its normal towards the crown center.
//   PositionOS / NormalOS: the mesh vertex in object space.
//   PositionWS: the same vertex in world space, so trees side by side sway out of step.
//   CrownCenter: the center of the crown in object space (used by Spherize only).
void CozyFoliageVertex_float(
    float3 PositionOS, float3 NormalOS, float3 PositionWS, float4 VertexColor, float Time,
    float3 CrownCenter, float Spherize,
    float WindStrength, float WindSpeed, float WindFlutter, float3 WindDirection,
    out float3 OutPositionOS, out float3 OutNormalOS)
{
    // Spherized normal: the direction from the crown center to the vertex.
    float3 fromCenter = PositionOS - CrownCenter;
    float3 sphereNormal = fromCenter / max(length(fromCenter), 1e-4);
    float3 blendedNormal = lerp(NormalOS, sphereNormal, saturate(Spherize));
    OutNormalOS = normalize(blendedNormal + 1e-5);

    float swayWeight = VertexColor.r;
    float3 windDirectionWS = normalize(float3(WindDirection.x, 0.0, WindDirection.z) + float3(1e-5, 0.0, 0.0));
    float windTime = Time * WindSpeed;

    // Slow gusts that roll across the world in the wind direction: the whole tree leans with them.
    float gustPhase = dot(PositionWS.xz, windDirectionWS.xz) * 0.05;
    float gust = sin(windTime * 0.6 - gustPhase) * 0.5 + 0.5;

    // A quicker back-and-forth sway on top of the gust.
    float sway = sin(windTime * 1.7 - gustPhase * 3.0 + PositionWS.y * 0.2);

    // Leaf flutter: every leaf card shakes a little on its own, mostly up and down.
    float flutterPhase = dot(PositionWS, float3(1.7, 2.3, 1.3));
    float flutter = sin(windTime * 6.0 + flutterPhase);

    float3 offsetWS = windDirectionWS * (gust * 0.7 + sway * 0.3) * WindStrength;
    offsetWS += float3(0.0, 1.0, 0.0) * flutter * WindFlutter * 0.1;
    offsetWS *= swayWeight;

    OutPositionOS = PositionOS + TransformWorldToObjectDir(offsetWS, false);
}

// Where the leaves read the sun's shadow map: moved Offset meters toward the sun. The shadow map only knows how
// far from the sun the first blocker is, not who it is, so a leaf can't tell its own crown from a rock. Read
// from a point outside the crown, the crown no longer shadows itself (no dark blotches inside it), while things
// between the sun and the tree (a house, a hill, another tree) still do. Only a blocker closer than Offset is lost.
void CozyFoliageShadowPosition_float(float3 PositionWS, float Offset, out float3 ShadowPositionWS)
{
#ifdef SHADERGRAPH_PREVIEW
    float3 lightDirection = normalize(float3(1.0, 1.0, -0.4));
#else
    float3 lightDirection = GetMainLight().direction;
#endif
    ShadowPositionWS = PositionWS + lightDirection * max(Offset, 0.0);
}

void CozyFoliageShadowPosition_half(half3 PositionWS, half Offset, out half3 ShadowPositionWS)
{
    float3 shadowPosition;
    CozyFoliageShadowPosition_float(PositionWS, Offset, shadowPosition);
    ShadowPositionWS = shadowPosition;
}

// Leaf color, alpha for the cutout, and the crown's vertex color occlusion.
//   LeafTexture: the leaf texture sample. LeafColor: the material's Leaf Color, the color of the leaves.
//   TextureColor: 0 (default) paints the leaves exactly the Leaf Color, the texture only cuts out the leaf shape
//   (no dark edges from the texture's drawing or from the black around the leaves bleeding in at the cutout);
//   1 multiplies the Leaf Color by the texture's own color, for painted leaf textures.
void CozyFoliageSurface_float(
    float4 LeafTexture, float4 LeafColor, float4 VertexColor, float OcclusionStrength, float TextureColor,
    out float3 Albedo, out float Alpha, out float Occlusion)
{
    Albedo = lerp(1.0, LeafTexture.rgb, saturate(TextureColor)) * LeafColor.rgb;
    Alpha = LeafTexture.a * LeafColor.a;
    Occlusion = lerp(1.0, VertexColor.g, saturate(OcclusionStrength));
}

// Translucency: sunlight (or moonlight) shining through the leaves. Used by the Cozy Foliage Lighting subgraph,
// added on top of the lit leaf color.
//   - Looking toward the light through the crown, the leaves glow: the light that comes out of the far side
//     of a leaf toward the eye. Bending the light direction by the (spherized) normal makes the glow wrap
//     around the edge of the crown, brightest on the rim, the classic backlit-tree look.
//   - Leaves facing away from the light still get a little light through them, so the shaded side of the
//     crown is soft instead of flat.
//   - Thin outer leaves pass more light than the dense inside of the crown (the vertex color occlusion).
//   - Shadows only dim it, never fully: light scatters through a crown, and the leaves facing the camera on
//     a backlit tree are always in the crown's own shadow.
//   Albedo: lit leaf color. NormalWS: the leaf normal (spherized). ViewDirWS: from the surface to the camera.
//   ShadowAtten: main light shadow. SunOcclusion: baked occlusion on sunlight. Occlusion: crown occlusion.
//   Strength, Color, Sharpness: material settings (Sharpness: how tight the glow is around the light).
void CozyFoliageTranslucency_float(
    float3 Albedo, float3 NormalWS, float3 ViewDirWS, float ShadowAtten, float SunOcclusion, float Occlusion,
    float Strength, float3 Color, float Sharpness,
    out float3 Translucency)
{
#ifdef SHADERGRAPH_PREVIEW
    float3 lightDirection = normalize(float3(1.0, 1.0, -0.4));
    float3 lightColor = 1.0;
#else
    Light mainLight = GetMainLight();
    float3 lightDirection = mainLight.direction;
    float3 lightColor = mainLight.color * mainLight.distanceAttenuation;
#endif
    float3 normal = normalize(NormalWS);
    float3 toCamera = normalize(ViewDirWS);

    // Bent away from the normal: the edge of the crown that faces the sun on screen (where the light only grazes
    // through a few leaves) lines up with the eye and glows the most, the "silver lining". Bending toward the
    // normal would light the opposite edge instead.
    float3 bentLight = normalize(lightDirection - normal * 0.5);
    float throughLeaves = pow(saturate(dot(toCamera, -bentLight)), max(Sharpness, 1.0));
    float backSide = saturate(dot(-normal, lightDirection)) * 0.35;

    // The crown is thick where it faces the camera (its middle) and thin at its rim, where the light only
    // crosses a few leaves: the glow is strongest on the silhouette. The spherized normal tells which is which.
    float rim = 1.0 - saturate(dot(normal, toCamera));
    throughLeaves *= lerp(0.3, 1.0, rim * rim * (3.0 - 2.0 * rim));
    float thinness = lerp(0.4, 1.0, saturate(Occlusion));
    float lightReach = lerp(0.6, 1.0, saturate(ShadowAtten)) * saturate(SunOcclusion);

    // A backlit leaf is about as bright as a sunlit one (leaves pass roughly as much light as they reflect),
    // and the leaf color is dark, so the glow gets a gain to read at all.
    const float glowGain = 3.0;
    Translucency = Albedo * Color * lightColor * (throughLeaves + backSide) * thinness * lightReach
        * glowGain * max(Strength, 0.0);
}

void CozyFoliageTranslucency_half(
    half3 Albedo, half3 NormalWS, half3 ViewDirWS, half ShadowAtten, half SunOcclusion, half Occlusion,
    half Strength, half3 Color, half Sharpness,
    out half3 Translucency)
{
    float3 result;
    CozyFoliageTranslucency_float(Albedo, NormalWS, ViewDirWS, ShadowAtten, SunOcclusion, Occlusion,
        Strength, Color, Sharpness, result);
    Translucency = (half3)result;
}

#endif
