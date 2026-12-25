#include "Generated/InputLayouts.hlsli"
#include "Generated/Bindings/GeometryPass.Bindings.hlsli"

struct VSOutput
{
    float3 Normal   : NORMAL;
    float4 Position : SV_Position;
};

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_VERTEX
// ====================================================
//                    Vertex Shader
// ====================================================

VSOutput VSMain(Vertex vsInput)
{
    VSOutput output;
    float4 worldPosition = mul(float4(vsInput.Position, 1.0f), objectConstants[0].World);
    output.Position = mul(worldPosition, frameConstants.ViewProjectionMatrix);
    output.Normal = normalize(mul(float4(vsInput.Normal, 0.0f), objectConstants[0].WorldInverseTranspose).xyz);

    return output;
}

#endif

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_PIXEL
// ====================================================
//                    Pixel Shader
// ====================================================

float4 PSMain(VSOutput input) : SV_Target0
{
    return float4(normalize(input.Normal), 0.0f);
}

#endif
