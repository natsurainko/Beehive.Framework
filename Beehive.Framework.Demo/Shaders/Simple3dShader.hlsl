#include "/Generated/InputLayouts.hlsli"

// Temporary fixed camera until root-signature CBV/SRV binding is generated.
// Matrices follow the same row-vector convention as System.Numerics,
// so mul(vector, matrix) applies them in order.
static const float4x4 World = float4x4(
    1.0f, 0.0f, 0.0f, 0.0f,
    0.0f, 1.0f, 0.0f, 0.0f,
    0.0f, 0.0f, 1.0f, 0.0f,
    0.0f, 0.0f, 0.0f, 1.0f);

// Camera fixed at (2.5, 2.5, 2.5) looking at the origin,
// so the +X / +Y / +Z faces are visible at the same time.
static const float4x4 View = float4x4(
     0.707107f, -0.408248f, 0.577350f, 0.0f,
     0.0f,       0.816497f, 0.577350f, 0.0f,
    -0.707107f, -0.408248f, 0.577350f, 0.0f,
     0.0f,       0.0f,     -4.330127f, 1.0f);

static const float4x4 Projection = float4x4(
    0.974279f, 0.0f,      0.0f,      0.0f,
    0.0f,      1.732051f, 0.0f,      0.0f,
    0.0f,      0.0f,     -1.001001f, -1.0f,
    0.0f,      0.0f,     -0.100100f,  0.0f);

struct VSOutput
{
    float3 Normal   : NORMAL;
    float4 Position : SV_Position;
    float2 UV       : TEXCOORD0;
};

VSOutput VSMain(Vertex vsInput)
{
    VSOutput output;

    float4 worldPosition = mul(float4(vsInput.Position, 1.0f), World);

    output.Position = mul(mul(worldPosition, View), Projection);
    output.Normal = normalize(vsInput.Normal);
    output.UV = vsInput.TexCoord;

    return output;
}

float4 PSMain(VSOutput input) : SV_Target0
{
    float3 normal = normalize(input.Normal);
    float3 lightDirection = normalize(float3(0.4f, 0.7f, 0.6f));

    float diffuse = saturate(dot(normal, lightDirection));
    float3 ambient = float3(0.12f, 0.14f, 0.18f);
    float3 albedo = float3(0.95f, 0.55f, 0.25f);

    return float4(ambient + albedo * diffuse, 1.0f);
}
