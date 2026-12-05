#ifndef BEEHIVE_DEPTH_HLSLI
#define BEEHIVE_DEPTH_HLSLI

// Depth helpers adapted from Meshix (shaders/depth.hlsli).
// FrameConstants matrices use System.Numerics' row-vector convention,
// so vectors are multiplied on the left: mul(vector, matrix).

float LinearizeDepth(float depth, float nearZ, float farZ)
{
    return nearZ * farZ / (farZ - depth * (farZ - nearZ));
}

float LinearizeDepth(float depth, float4 nearFarProjScale)
{
    return LinearizeDepth(depth, nearFarProjScale.x, nearFarProjScale.y);
}

float3 ReconstructWorldPosition(float2 texCoord, float depth, float4x4 inverseViewProjection)
{
    float  ndcX  = mad(texCoord.x,  2.0, -1.0);
    float  ndcY  = mad(texCoord.y, -2.0,  1.0);
    float4 world = mul(float4(ndcX, ndcY, depth, 1.0), inverseViewProjection);
    return world.xyz / world.w;
}

float3 ReconstructViewPosition(float2 texCoord, float depth, float4 nearFarProjScale)
{
    float linearDepth = LinearizeDepth(depth, nearFarProjScale);
    float ndcX = mad(texCoord.x,  2.0, -1.0);
    float ndcY = mad(texCoord.y, -2.0,  1.0);
    return float3(
        ndcX / nearFarProjScale.z * linearDepth,
        ndcY / nearFarProjScale.w * linearDepth,
        -linearDepth
    );
}

#endif // BEEHIVE_DEPTH_HLSLI
