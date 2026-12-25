namespace Beehive.Framework.Graphics.Buffers;

public abstract class IndexBuffer<TIndex> : IDisposable where TIndex : unmanaged
{
    public GraphicsBufferHandle Handle { get; protected set; }
    
    public uint Count { get; protected set; }
    
    public abstract void Dispose();
}
