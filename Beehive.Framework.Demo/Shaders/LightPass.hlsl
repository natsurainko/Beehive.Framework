#include "/Generated/BufferLayouts.hlsli"
#include "/Generated/Bindings/LightPass.Bindings.hlsli"
#include "/Include/Depth.hlsli"

struct VSOutput
{
    float4 Position : SV_Position;
    float2 UV       : TEXCOORD0;
};

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_VERTEX
// ====================================================
//                    Vertex Shader
// ====================================================

VSOutput VSMain(uint id : SV_VertexID)
{
    VSOutput output;

    output.UV = float2((id << 1) & 2, id & 2);
    output.Position = float4(output.UV * float2(2, -2) + float2(-1, 1), 0, 1);

    return output;
}

#endif

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_PIXEL
// ====================================================
//                    Pixel Shader
// ====================================================

static const float3 BackgroundColor = float3(0.08f, 0.09f, 0.12f);

float4 PSMain(VSOutput input) : SV_Target0
{
    float depth = gDepth.Sample(NearestSampler, input.UV);

    // The cleared far plane has no geometry behind it.
    if (depth >= 1.0f)
        return float4(BackgroundColor, 1.0f);

    float3 worldPosition = ReconstructWorldPosition(input.UV, depth, frameConstants.InverseViewProjectionMatrix);
    float3 viewDirection = normalize(frameConstants.CameraPosition - worldPosition);
    float3 normal = normalize(gNormal.Sample(NearestSampler, input.UV).xyz);

    if (dot(normal, viewDirection) < 0.0f)
        normal = -normal;

    float3 lightDirection = normalize(float3(0.4f, 0.7f, 0.6f));
    float diffuse = saturate(dot(normal, lightDirection));
    float3 ambient = float3(0.12f, 0.14f, 0.18f);
    float3 albedo = float3(0.95f, 0.55f, 0.25f);

    return float4(ambient + albedo * diffuse, 1.0f);
}

#endif
