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

// Leaf color, alpha for the cutout, and the crown's vertex color occlusion.
void CozyFoliageSurface_float(
    float4 LeafColor, float4 Tint, float4 VertexColor, float OcclusionStrength,
    out float3 Albedo, out float Alpha, out float Occlusion)
{
    Albedo = LeafColor.rgb * Tint.rgb;
    Alpha = LeafColor.a * Tint.a;
    Occlusion = lerp(1.0, VertexColor.g, saturate(OcclusionStrength));
}

#endif
