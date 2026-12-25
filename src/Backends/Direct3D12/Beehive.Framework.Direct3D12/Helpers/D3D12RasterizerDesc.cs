using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12RasterizerDesc
{
    public static RasterizerDesc Default() => new()
    {
        FillMode = FillMode.Solid,
        CullMode = CullMode.Back,
        FrontCounterClockwise = false,
        DepthBias = D3D12.DefaultDepthBias,
        DepthBiasClamp = 0f,
        SlopeScaledDepthBias = 0f,
        DepthClipEnable = true,
        MultisampleEnable = false,
        AntialiasedLineEnable = false,
        ForcedSampleCount = 0,
        ConservativeRaster = ConservativeRasterizationMode.Off
    };
}
