using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Rendering.Buffers;

public sealed unsafe class D3D12IndexBuffer<TIndex> : IndexBuffer<TIndex> where TIndex : unmanaged
{
    private readonly D3D12GraphicsBuffer _buffer;

    internal IndexBufferView BufferView;

    private D3D12IndexBuffer(D3D12GraphicsBuffer buffer, uint count, Format format)
    {
        _buffer = buffer;
        Count  = count;
        BufferView = new IndexBufferView
        {
            BufferLocation = buffer.GetGpuVirtualAddress(),
            Format         = format,
            SizeInBytes    = (uint)(sizeof(TIndex) * count)
        };
        Handle = new GraphicsBufferHandle(buffer.GetGpuVirtualAddress());
    }

    internal static D3D12IndexBuffer<TIndex> Create(
        ID3D12Device* device,
        D3D12CommandList commandList,
        D3D12StagingBufferPool stagingBufferPool,
        ReadOnlySpan<TIndex> data)
    {
        Format format = GetIndexFormat();
        ulong sizeInByte = (ulong)(sizeof(TIndex) * data.Length);

        var buffer = D3D12GraphicsBuffer.Create(device, sizeInByte, ResourceStates.Common);
        var allocation = stagingBufferPool.Allocate(sizeInByte);

        Unsafe.CopyBlock(
            allocation.CpuPointer,
            Unsafe.AsPointer(ref MemoryMarshal.GetReference(data)),
            unchecked((uint)sizeInByte)
        );

        commandList.GetD3D12GraphicsCommandList()->CopyBufferRegion(
            buffer.GetResource(),
            0,
            allocation.Resource,
            allocation.Offset,
            sizeInByte
        );

        return new D3D12IndexBuffer<TIndex>(buffer, (uint)data.Length, format);
    }

    private static Format GetIndexFormat()
    {
        if (typeof(TIndex) == typeof(uint))
            return Format.FormatR32Uint;

        if (typeof(TIndex) == typeof(ushort))
            return Format.FormatR16Uint;

        throw new NotSupportedException($"Index type '{typeof(TIndex)}' is not supported; use ushort or uint.");
    }

    public override void Dispose() => _buffer.Dispose();
}
