using Beehive.Framework.Graphics.Buffers;
using Beehive.Framework.Metal.Graphics;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public abstract class MetalUploadBuffer<TLayout> : IMetalBuffer, IDisposable where TLayout : unmanaged
{
    private readonly MetalGraphicsDevice _graphicsDevice;
    private readonly MTLBuffer[] _buffers = new MTLBuffer[MetalGraphicsDevice.FramesInFlight];

    protected readonly TLayout[] Values;

    public MTLBuffer Buffer => _buffers[_graphicsDevice.FrameIndex];
    public GraphicsBufferHandle Handle => new((ulong)Buffer.NativePtr);

    protected unsafe MetalUploadBuffer(MetalGraphicsDevice graphicsDevice, uint count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        _graphicsDevice = graphicsDevice;
        Values = new TLayout[checked((int)count)];

        nuint byteCount = checked((nuint)sizeof(TLayout) * count);
        for (int i = 0; i < _buffers.Length; i++)
        {
            _buffers[i] = graphicsDevice.Device.MakeBuffer(byteCount, MTLResourceOptions.StorageModeShared);
            if (!_buffers[i].IsNull) continue;

            Dispose();
            throw new InvalidOperationException($"Metal upload buffer allocation failed ({byteCount} bytes).");
        }
    }

    public unsafe void Upload()
    {
        // The GPU has completed this slot. Spans may have changed without a setter.
        var destination = new Span<TLayout>((void*)Buffer.Contents(), Values.Length);
        Values.AsSpan().CopyTo(destination);
    }

    public void Dispose()
    {
        for (int i = 0; i < _buffers.Length; i++)
        {
            MetalBufferStorage.Release(ref _buffers[i]);
        }
    }
}
