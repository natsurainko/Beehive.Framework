using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed class DXGISwapChainBuffer(
    DXGISwapChain swapChain,
    uint frameIndex,
    in ComPtr<ID3D12Resource> resource) : D3D12GraphicsResource(resource)
{
    public uint FrameIndex { get; } = frameIndex;

    internal unsafe void RefreshBufferResource()
    {
        Reset();
        SilkMarshal.ThrowHResult(swapChain.GetDXGISwapChain()->GetBuffer(FrameIndex, out ComPtr<ID3D12Resource> resource));
        Resource = resource;
    }
}
