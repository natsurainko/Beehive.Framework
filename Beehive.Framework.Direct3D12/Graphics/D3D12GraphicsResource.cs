using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics;

/// <summary>
/// Resource usage collected across all passes of a render pipeline. Creation
/// parameters that depend on how a resource is viewed are derived from it.
/// </summary>
[Flags]
public enum D3D12GraphicsResourceUsage
{
    None = 0,
    ShaderResource = 1 << 0,
    UnorderedAccess = 1 << 1,
    RenderTarget = 1 << 2,
    DepthStencil = 1 << 3,
    Present = 1 << 4,
}

public class D3D12GraphicsResource(in ComPtr<ID3D12Resource> resource) : IDisposable
{
    protected ComPtr<ID3D12Resource> Resource = resource;
    
    private readonly ResourceDesc _resourceDesc = resource.GetDesc();

    public void Reset()
    {
        Resource.Dispose();
        Resource = default;
    }

    public unsafe ID3D12Resource* GetResource() => Resource.Handle;
    public ResourceDesc GetDesc() => _resourceDesc;

    public void Dispose() => Reset();
}
