using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12DepthStencilDesc
{
    public static DepthStencilDesc Default()
    {
        var stencilOp = new DepthStencilopDesc
        {
            StencilFailOp = StencilOp.Keep,
            StencilDepthFailOp = StencilOp.Keep,
            StencilPassOp = StencilOp.Keep,
            StencilFunc = ComparisonFunc.Always
        };

        return new DepthStencilDesc
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunc.Less,
            StencilEnable = false,
            StencilReadMask = (byte)D3D12.DefaultStencilReadMask,
            StencilWriteMask = (byte)D3D12.DefaultStencilWriteMask,
            FrontFace = stencilOp,
            BackFace = stencilOp
        };
    }
}

public static class D3D12DepthStencilDesc1
{
    public static DepthStencilDesc1 Default()
    {
        var stencilOp = new DepthStencilopDesc
        {
            StencilFailOp = StencilOp.Keep,
            StencilDepthFailOp = StencilOp.Keep,
            StencilPassOp = StencilOp.Keep,
            StencilFunc = ComparisonFunc.Always
        };

        return new DepthStencilDesc1
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunc.Less,
            StencilEnable = false,
            StencilReadMask = (byte)D3D12.DefaultStencilReadMask,
            StencilWriteMask = (byte)D3D12.DefaultStencilWriteMask,
            FrontFace = stencilOp,
            BackFace = stencilOp,
            DepthBoundsTestEnable = false
        };
    }
}


public static class D3D12DepthStencilDesc2
{
    public static DepthStencilDesc2 Default()
    {
        var stencilOp = new DepthStencilopDesc1
        {
            StencilFailOp = StencilOp.Keep,
            StencilDepthFailOp = StencilOp.Keep,
            StencilPassOp = StencilOp.Keep,
            StencilFunc = ComparisonFunc.Always,
            StencilReadMask = (byte)D3D12.DefaultStencilReadMask,
            StencilWriteMask = (byte)D3D12.DefaultStencilWriteMask
        };

        return new DepthStencilDesc2
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunc.Less,
            StencilEnable = false,
            FrontFace = stencilOp,
            BackFace = stencilOp,
            DepthBoundsTestEnable = false
        };
    }
}
