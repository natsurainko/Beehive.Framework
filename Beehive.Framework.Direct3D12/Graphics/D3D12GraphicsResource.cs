using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics;

public class D3D12GraphicsResource(in ComPtr<ID3D12Resource> resource) : IDisposable
{
    protected ComPtr<ID3D12Resource> Resource = resource;

    public void Reset()
    {
        Resource.Dispose();
        Resource = default;
    }

    public unsafe ID3D12Resource* GetResource() => Resource.Handle;
    public unsafe ResourceDesc GetDesc() => Resource.Handle->GetDesc();
    public unsafe ulong GetGpuVirtualAddress() => Resource.Handle->GetGPUVirtualAddress();

    public void Dispose() => Reset();
}
