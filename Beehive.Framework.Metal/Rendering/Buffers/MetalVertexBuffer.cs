using Beehive.Framework.Rendering.Buffers;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public sealed class MetalVertexBuffer<TVertex> : VertexBuffer<TVertex> where TVertex : unmanaged
{
    private MTLBuffer _buffer;

    internal MTLBuffer Buffer => _buffer;

    public unsafe MetalVertexBuffer(MTLDevice device, ReadOnlySpan<TVertex> data)
    {
        _buffer = MetalBufferStorage.Copy(device, data);
        Handle = new((ulong)_buffer.NativePtr);
        Count = (uint)data.Length;
        Stride = (uint)sizeof(TVertex);
    }

    public override void Dispose()
    {
        MetalBufferStorage.Release(ref _buffer);
        Handle = default;
    }
}
