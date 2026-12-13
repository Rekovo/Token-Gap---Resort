#ifndef RESORT_ISLAND_SURFACE_INCLUDED
#define RESORT_ISLAND_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct IslandVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
    half fog : TEXCOORD2;
};

IslandVaryings IslandVertex(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
{
    IslandVaryings output;
    output.positionWS = TransformObjectToWorld(positionOS);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.uv = uv;
    output.fog = ComputeFogFactor(output.positionCS.z);
    return output;
}

// Shared by land and water so the surf follows the same coastline as the beach.
float ShoreDistance(float2 position)
{
    float angle = atan2(position.y, position.x + 0.00001);
    float radius = 11.55 + 0.48 * cos(angle * 2.0 + 0.2)
        + 0.43 * sin(angle * 3.0 - 0.4) + 0.26 * cos(angle * 5.0 + 0.8);
    return length(position) - radius;
}

// Mirror each crop to hide seams in the original reference swatches.
float2 IslandTile(float2 position)
{
    return 1.0 - abs(frac(position * 0.5) * 2.0 - 1.0);
}

#endif
