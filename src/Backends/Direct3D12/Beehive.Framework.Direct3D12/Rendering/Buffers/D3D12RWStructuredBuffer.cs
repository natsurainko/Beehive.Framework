using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Descriptor;
using Beehive.Framework.Direct3D12.Helpers;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Rendering.Buffers;

/// <summary>
/// A GPU-written structured buffer. It lives in a default (GPU-only) heap; CPU access
/// and uploads are not supported.
/// </summary>
public unsafe class D3D12RWStructuredBuffer<TData> : IDisposable where TData : unmanaged
{
    private readonly D3D12GraphicsBuffer _buffer;
    private bool _disposed;

    public uint Count { get; }

    public D3D12RWStructuredBuffer(ID3D12Device* device, uint elementCount)
    {
        Count = elementCount;

        _buffer = D3D12GraphicsBuffer.Create(
            device,
            (ulong)(sizeof(TData) * elementCount),
            ResourceStates.Common,
            ResourceFlags.AllowUnorderedAccess,
            heapProperties: D3D12HeapProperties.Create()
        );
    }

    public D3D12GraphicsBuffer GetRenderBuffer() => _buffer;

    public ulong GetGpuVirtualAddress() => _buffer.GetGpuVirtualAddress();

    /// <summary>Creates a structured-buffer unordered-access view for this buffer.</summary>
    public void CreateUnorderedAccessView(ID3D12Device* device, CpuDescriptorHandle handle)
    {
        UnorderedAccessViewDesc desc = new()
        {
            Format = Format.FormatUnknown,
            ViewDimension = UavDimension.Buffer
        };
        desc.Anonymous.Buffer.FirstElement = 0;
        desc.Anonymous.Buffer.NumElements = Count;
        desc.Anonymous.Buffer.StructureByteStride = (uint)sizeof(TData);

        device->CreateUnorderedAccessView(_buffer.GetResource(), null, ref desc, handle);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _buffer.Dispose();
    }
}
