using Beehive.Framework.Graphics.Buffers;
using Beehive.Framework.Metal.Graphics;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public sealed class MetalRWStructuredBuffer<TLayout> : IMetalBuffer, IDisposable where TLayout : unmanaged
{
    private MTLBuffer _buffer;

    public MTLBuffer Buffer => _buffer;
    public GraphicsBufferHandle Handle => new((ulong)_buffer.NativePtr);
    public uint Count { get; }

    public unsafe MetalRWStructuredBuffer(MetalGraphicsDevice graphicsDevice, uint count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        Count = count;
        nuint byteCount = checked((nuint)sizeof(TLayout) * count);
        _buffer = graphicsDevice.Device.MakeBuffer(byteCount, MTLResourceOptions.StorageModePrivate);
        if (_buffer.IsNull)
            throw new InvalidOperationException($"Metal RW structured buffer allocation failed ({byteCount} bytes).");
    }

    public void Dispose()
        => MetalBufferStorage.Release(ref _buffer);
}
