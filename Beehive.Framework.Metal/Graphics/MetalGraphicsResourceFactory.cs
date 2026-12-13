using Beehive.Framework.Graphics;
using Beehive.Framework.Metal.Rendering.Buffers;
using Beehive.Framework.Rendering.Buffers;
using Metal.NET;

namespace Beehive.Framework.Metal.Graphics;

public sealed class MetalGraphicsResourceFactory(MTLDevice device) : IGraphicsResourceFactory
{
    public VertexBuffer<TVertex> CreateVertexBuffer<TVertex>(ReadOnlySpan<TVertex> data) where TVertex : unmanaged
        => new MetalVertexBuffer<TVertex>(device, data);

    public IndexBuffer<TIndex> CreateIndexBuffer<TIndex>(ReadOnlySpan<TIndex> data) where TIndex : unmanaged
        => new MetalIndexBuffer<TIndex>(device, data);
}
