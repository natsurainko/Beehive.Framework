using Beehive.Framework.Graphics;

namespace Beehive.Framework.Rendering.Buffers;

public abstract class VertexBuffer<TVertex> : IDisposable where TVertex : unmanaged
{
    public GraphicsBufferHandle Handle { get; protected set; }
    
    public uint Count { get; protected set; }
    
    public uint Stride { get; protected set; }
    
    public abstract void Dispose();
}
