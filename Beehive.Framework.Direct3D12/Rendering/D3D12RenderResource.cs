using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Rendering;

public enum RenderResourceKind
{
    None,
    Texture,
    Buffer,
}

/// <summary>
/// Owns one COM reference. Resource states and synchronization belong to the pipeline's static plan,
/// not to a second mutable state tracker on the wrapper.
/// </summary>
public class D3D12RenderResource : IDisposable
{
    protected ComPtr<ID3D12Resource> _resource;

    public RenderResourceKind Kind { get; }

    protected D3D12RenderResource(RenderResourceKind kind) => Kind = kind;

    public D3D12RenderResource(RenderResourceKind kind, in ComPtr<ID3D12Resource> resource) : this(kind)
    {
        _resource = resource;
    }

    public void Reset()
    {
        _resource.Dispose();
        _resource = default;
    }

    public unsafe ID3D12Resource* GetResource() => _resource.Handle;
    public unsafe ResourceDesc GetDesc() => _resource.Handle->GetDesc();
    public unsafe ulong GetGpuVirtualAddress() => _resource.Handle->GetGPUVirtualAddress();

    public void Dispose() => Reset();
}
