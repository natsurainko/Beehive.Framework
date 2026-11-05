using Beehive.Framework.Direct3D12.Rendering;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed class DXGISwapChainBuffer : D3D12RenderResource
{
    private readonly DXGISwapChain _swapChain;

    public uint FrameIndex { get; }

    internal DXGISwapChainBuffer(DXGISwapChain swapChain, uint frameIndex) : base(RenderResourceKind.Texture)
    {
        _swapChain = swapChain;
        FrameIndex = frameIndex;
        RefreshBufferResource();
    }
    
    internal unsafe void RefreshBufferResource()
    {
        SilkMarshal.ThrowHResult(_swapChain.GetDXGISwapChain()->GetBuffer(FrameIndex, out ComPtr<ID3D12Resource> resource));
        _resource.Dispose();
        _resource = resource;
    }
}
