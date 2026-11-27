#include "/Generated/InputLayouts.hlsli"
#include "/Generated/BufferLayouts.hlsli"

struct VSOutput
{
    float3 Normal   : NORMAL;
    float4 Position : SV_Position;
    float2 UV       : TEXCOORD0;
};

VSOutput VSMain(Vertex vsInput, uint id : SV_VertexID)
{
    VSOutput output;

    output.UV = float2((id << 1) & 2, id & 2);
    output.Position = float4(output.UV * float2(2, -2) + float2(-1, 1), 0, 1);
    output.Normal = vsInput.Normal;

    return output;
}

float4 PSMain(VSOutput input) : SV_Target0
{
    float2 uv = input.UV;
    return float4(uv.x, uv.y, 1.0 - uv.x, 1.0);
}
