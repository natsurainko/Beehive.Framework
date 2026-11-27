using Beehive.Framework.Graphics;

namespace Beehive.Framework.Rendering.Buffers;

public abstract class VertexBuffer<TVertex> where TVertex : unmanaged
{
    public GraphicsBufferHandle Handle { get; protected set; }
    
    uint Count { get; }
}
