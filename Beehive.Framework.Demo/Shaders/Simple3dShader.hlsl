#include "/Generated/InputLayouts.hlsli"
#include "/Generated/Bindings/PresentPass.Bindings.hlsli"

struct VSOutput
{
    float3 Normal   : NORMAL;
    float4 Position : SV_Position;
    float2 UV       : TEXCOORD0;
};

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_VERTEX
// ====================================================
//                    Vertex Shader
// ====================================================

VSOutput VSMain(Vertex vsInput)
{
    VSOutput output;

    // FrameConstants uses System.Numerics' row-vector convention,
    // so mul(vector, matrix) applies the view-projection in the expected order.
    output.Position = mul(float4(vsInput.Position, 1.0f), frameConstants.ViewProjectionMatrix);
    output.Normal = normalize(vsInput.Normal);
    output.UV = vsInput.TexCoord;

    return output;
}

#endif

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_PIXEL
// ====================================================
//                    Pixel Shader
// ====================================================

float4 PSMain(VSOutput input) : SV_Target0
{
    float3 normal = normalize(input.Normal);
    float3 lightDirection = normalize(float3(0.4f, 0.7f, 0.6f));

    float diffuse = saturate(dot(normal, lightDirection));
    float3 ambient = float3(0.12f, 0.14f, 0.18f);
    float3 albedo = float3(0.95f, 0.55f, 0.25f);

    return float4(ambient + albedo * diffuse, 1.0f);
}

#endif
