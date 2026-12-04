#include "/Generated/InputLayouts.hlsli"
#include "/Generated/Bindings/GeometryPass.Bindings.hlsli"

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_VERTEX
// ====================================================
//                    Vertex Shader
// ====================================================

struct VSOutput
{
//    float3 Normal   : NORMAL;
//    float2 UV       : TEXCOORD0;
    float4 Position : SV_Position;
};

VSOutput VSMain(Vertex vsInput)
{
    VSOutput output;
    output.Position = mul(float4(vsInput.Position, 1.0f), frameConstants.ViewProjectionMatrix);
    
    return output;
}

#endif
