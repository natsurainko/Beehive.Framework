using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12BlendDesc
{
    public static BlendDesc Default()
    {
        var desc = new BlendDesc
        {
            AlphaToCoverageEnable = false,
            IndependentBlendEnable = false
        };

        var renderTarget = new RenderTargetBlendDesc
        {
            BlendEnable = false,
            LogicOpEnable = false,
            SrcBlend = Blend.One,
            DestBlend = Blend.Zero,
            BlendOp = BlendOp.Add,
            SrcBlendAlpha = Blend.One,
            DestBlendAlpha = Blend.Zero,
            BlendOpAlpha = BlendOp.Add,
            LogicOp = LogicOp.Noop,
            RenderTargetWriteMask = (byte)ColorWriteEnable.All
        };

        for (var i = 0; i < D3D12.SimultaneousRenderTargetCount; i++)
            desc.RenderTarget[i] = renderTarget;

        return desc;
    }
}
