#include "Generated/BufferLayouts.hlsli"
#include "Generated/Bindings/ComputeTestPass.Bindings.hlsli"

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_COMPUTE
// ====================================================
//                    Compute Shader
// ====================================================

[numthreads(64, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    float4 value = items[id.x].World[3];
    output[id.x] = items[id.x];
    outputTexture[id.xy] = value;
    outputTextureArray[uint3(id.xy, 0)] = value;
}
#endif
