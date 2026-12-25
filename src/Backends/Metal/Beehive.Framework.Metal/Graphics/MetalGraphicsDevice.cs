using Metal.NET;
using Microsoft.Extensions.Logging;

namespace Beehive.Framework.Metal.Graphics;

public sealed class MetalGraphicsDevice : IDisposable
{
    // CPU upload slots are independent of the order in which CAMetalLayer recycles drawables.
    internal const int FramesInFlight = 2;

    private readonly MTLCommandBuffer[] _submitted = new MTLCommandBuffer[FramesInFlight];
    private readonly MTLCommandQueue _queue;
    private bool _disposed;

    public MTLDevice Device { get; }
    public int FrameIndex { get; private set; }
    public MTLCommandBuffer Commands { get; private set; }

    public MetalGraphicsDevice(ILogger<MetalGraphicsDevice> logger)
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(15))
            throw new PlatformNotSupportedException("The Metal backend requires macOS 15 or later.");

        using var pool = new NSAutoreleasePool();
        Device = MTLDevice.CreateSystemDefaultDevice();
        if (Device.IsNull)
            throw new PlatformNotSupportedException("No default Metal device found.");

        _queue = Device.MakeCommandQueue();
        if (_queue.IsNull)
        {
            Device.Dispose();
            throw new InvalidOperationException("Metal could not create a command queue.");
        }

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Metal GPU: {Name}", Device.Name.ToString());
    }

    internal void WaitForFrameSlot() => WaitForSlot(FrameIndex);

    internal void BeginFrame()
    {
        Commands = _queue.MakeCommandBuffer();
        if (Commands.IsNull)
            throw new InvalidOperationException("Metal could not allocate a command buffer.");
    }

    internal void Submit(CAMetalDrawable drawable)
    {
        Commands.Present(drawable);
        Commands.Commit();
        // commandBuffer is autoreleased. Keep our own reference until the upload slot can be reused.
        _submitted[FrameIndex] = Commands.Retain();
        FrameIndex = (FrameIndex + 1) % FramesInFlight;
    }

    internal void EndFrame() => Commands = default;

    private void WaitForSlot(int slot)
    {
        if (_submitted[slot].IsNull) return;
        using var previous = _submitted[slot];
        _submitted[slot] = default;
        previous.WaitUntilCompleted();
        if (previous.Status == MTLCommandBufferStatus.Error)
            throw new InvalidOperationException($"Metal command buffer failed (frame slot {slot}): {MetalDiagnostics.Describe(previous.Error)}");
    }

    internal void WaitIdle()
    {
        // Drain every slot even when one of the submitted command buffers failed.
        InvalidOperationException? failure = null;
        for (int i = 0; i < _submitted.Length; i++)
        {
            try
            {
                WaitForSlot(i);
            }
            catch (InvalidOperationException exception)
            {
                failure ??= exception;
            }
        }

        if (failure is not null) throw failure;
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        try
        {
            WaitIdle();
        }
        finally
        {
            _queue.Dispose();
            Device.Dispose();
        }
    }
}
