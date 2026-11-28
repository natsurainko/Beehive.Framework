using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Rendering.Buffers;

public sealed unsafe class D3D12VertexBuffer<TVertex> : VertexBuffer<TVertex> where TVertex : unmanaged
{
    private readonly D3D12GraphicsBuffer _buffer;

    internal VertexBufferView BufferView;
    
    private D3D12VertexBuffer(D3D12GraphicsBuffer buffer, uint count)
    {
        _buffer = buffer;
        Count  = count;
        Stride = (uint)sizeof(TVertex);
        BufferView = new VertexBufferView
        {
            BufferLocation = buffer.GetGpuVirtualAddress(),
            SizeInBytes    = Stride * count,
            StrideInBytes  = Stride
        };
        Handle = new GraphicsBufferHandle(buffer.GetGpuVirtualAddress());
    }
    
    internal static D3D12VertexBuffer<TVertex> Create(
        ID3D12Device* device,
        D3D12CommandList commandList,
        D3D12StagingBufferPool stagingBufferPool,
        ReadOnlySpan<TVertex> data)
    {
        ulong sizeInByte = (ulong)(sizeof(TVertex) * data.Length);
        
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
        
        return new D3D12VertexBuffer<TVertex>(buffer, (uint)data.Length);
    }

    public override void Dispose() => _buffer.Dispose();
}
