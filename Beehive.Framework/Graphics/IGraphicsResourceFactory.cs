using Beehive.Framework.Rendering.Buffers;

namespace Beehive.Framework.Graphics;

public interface IGraphicsResourceFactory
{
    VertexBuffer<TVertex> CreateVertexBuffer<TVertex>(ReadOnlySpan<TVertex> data) where TVertex : unmanaged;
    
    IndexBuffer<TIndex> CreateIndexBuffer<TIndex>(ReadOnlySpan<TIndex> data) where TIndex : unmanaged;
}
