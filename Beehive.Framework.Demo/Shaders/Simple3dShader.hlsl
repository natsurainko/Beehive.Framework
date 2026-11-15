struct VSOutput
{
    float4 Position : SV_Position;
    float2 UV       : TEXCOORD0;
};

VSOutput VSMain(uint id : SV_VertexID)
{
    VSOutput output;

    output.UV = float2((id << 1) & 2, id & 2);
    output.Position = float4(output.UV * float2(2, -2) + float2(-1, 1), 0, 1);

    return output;
}

float4 PSMain(VSOutput input) : SV_Target0
{
    float2 uv = input.UV;
    return float4(uv.x, uv.y, 1.0 - uv.x, 1.0);
}
