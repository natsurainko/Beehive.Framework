using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12ClearValue
{
    public static unsafe ClearValue Color(Format format, float red = 0f, float green = 0f, float blue = 0f, float alpha = 0f)
    {
        var value = new ClearValue { Format = format };
        value.Anonymous.Color[0] = red;
        value.Anonymous.Color[1] = green;
        value.Anonymous.Color[2] = blue;
        value.Anonymous.Color[3] = alpha;
        return value;
    }

    public static ClearValue DepthStencil(Format format, float depth = 1f, byte stencil = 0) => new()
    {
        Format = format,
        Anonymous = new ClearValueUnion
        {
            DepthStencil = new DepthStencilValue { Depth = depth, Stencil = stencil }
        }
    };
}
