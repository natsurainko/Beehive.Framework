using Beehive.Framework.Rendering.Buffers;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public sealed class MetalIndexBuffer<TIndex> : IndexBuffer<TIndex> where TIndex : unmanaged
{
    private MTLBuffer _buffer;

    internal MTLBuffer Buffer => _buffer;
    internal MTLIndexType Type { get; }

    public MetalIndexBuffer(MTLDevice device, ReadOnlySpan<TIndex> data)
    {
        if (typeof(TIndex) == typeof(ushort))
            Type = MTLIndexType.UInt16;
        else if (typeof(TIndex) == typeof(uint))
            Type = MTLIndexType.UInt32;
        else
            throw new NotSupportedException("Metal index buffers require ushort or uint indices.");

        _buffer = MetalBufferStorage.Copy(device, data);
        Handle = new((ulong)_buffer.NativePtr);
        Count = (uint)data.Length;
    }

    public override void Dispose()
    {
        MetalBufferStorage.Release(ref _buffer);
        Handle = default;
    }
}
