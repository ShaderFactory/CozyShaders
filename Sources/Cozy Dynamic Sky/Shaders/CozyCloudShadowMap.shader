// Draws the cloud shadow map of the Cloud Shadows component: the clouds of the Cozy Dynamic Sky as seen from
// the ground looking at the light. It calls the sky's own cloud code (CozyClouds.hlsl), so both always match.
Shader "Hidden/Cozy Shaders/Cloud Shadow Map"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off
        Blend Off

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        Varyings Vertex(uint vertexID : SV_VertexID)
        {
            Varyings output;
            output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
            output.uv = GetFullScreenTriangleTexCoord(vertexID);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Cloud Cover"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "../SubGraphs/CozyClouds.hlsl"

            // Globals set by the Sky Controller, the same ones the sky reads.
            float _CozyCloudLayers;
            float _CozyCloudDensity;
            float _CozyCloudThickness;
            float _CozyCloudContrast;
            float _CozyCloudSpeed;
            float _CozyCloudHeight;
            float _CozyCloudCurvature;
            float _CozyCloudFrequency;
            float _CozyCloudOpacity;

            // Set by the Cloud Shadows component for each map.
            float4x4 _MapToWorld;
            float3 _TowardLight;
            float _GroundHeight;
            float _CloudTime;

            float4 Fragment(Varyings input) : SV_Target
            {
                float3 position = mul(_MapToWorld, float4(input.uv, 0.0, 1.0)).xyz;
                // Every point on this line toward the light has the same shadow. Use the one at the camera's
                // height, so the shadow the camera stands in is the cloud it sees in front of the sun.
                float towardLightHeight = max(_TowardLight.y, 0.02);
                position += _TowardLight * ((_GroundHeight - position.y) / towardLightHeight);

                return CozyCloudsCover(position, _TowardLight, _CozyCloudLayers, _CozyCloudDensity, _CozyCloudThickness,
                    _CozyCloudContrast, _CozyCloudSpeed, _CozyCloudHeight, _CozyCloudCurvature, _CozyCloudFrequency,
                    _CozyCloudOpacity, _CloudTime);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Light Cookie"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            TEXTURE2D(_CloudCoverMap);
            float _LastMip;
            float _Strength;

            float4 Fragment(Varyings input) : SV_Target
            {
                float cover = SAMPLE_TEXTURE2D_LOD(_CloudCoverMap, sampler_LinearClamp, input.uv, 0).r;
                // The smallest mip is the average cover. The map fades to it near the border, so the ground beyond
                // the map keeps the same overall brightness instead of ending in a visible line.
                float averageCover = SAMPLE_TEXTURE2D_LOD(_CloudCoverMap, sampler_LinearClamp, float2(0.5, 0.5), _LastMip).r;
                float distanceFromCenter = length(input.uv * 2.0 - 1.0);
                cover = lerp(cover, averageCover, smoothstep(0.75, 0.97, distanceFromCenter));
                return 1.0 - cover * _Strength;
            }
            ENDHLSL
        }
    }
}
