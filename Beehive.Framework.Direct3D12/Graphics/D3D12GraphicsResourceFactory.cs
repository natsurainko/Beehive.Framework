using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Direct3D12.Rendering.Buffers;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed unsafe class D3D12GraphicsResourceFactory(
    ID3D12Device10* device,
    D3D12CommandList commandList,
    D3D12StagingBufferPool stagingBufferPool) : IGraphicsResourceFactory
{
    public VertexBuffer<TVertex> CreateVertexBuffer<TVertex>(ReadOnlySpan<TVertex> data) where TVertex : unmanaged
        => D3D12VertexBuffer<TVertex>.Create((ID3D12Device*)device, commandList, stagingBufferPool, data);

    public IndexBuffer<TIndex> CreateIndexBuffer<TIndex>(ReadOnlySpan<TIndex> data) where TIndex : unmanaged
        => D3D12IndexBuffer<TIndex>.Create((ID3D12Device*)device, commandList, stagingBufferPool, data);
}
