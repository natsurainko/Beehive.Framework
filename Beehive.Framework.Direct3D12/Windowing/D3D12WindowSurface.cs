using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Options;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Windowing;

public sealed class D3D12WindowSurface : IWindowSurface
{
    private readonly D3D12GraphicsDevice _graphicsDevice;

    private IRenderPipeline? _pipeline;
    private bool _disposed;

    public NativeWindow NativeWindow { get; }

    public DXGISwapChain SwapChain { get; }

    public Vector2D<uint> FrameSize { get; private set; }

    public bool VSync
    {
        get => SwapChain.VSync;
        set => SwapChain.VSync = value;
    }

    public D3D12WindowSurface(
        NativeWindow nativeWindow,
        D3D12GraphicsDevice graphicsDevice,
        IOptions<WindowSurfaceOptions> options)
    {
        NativeWindow = nativeWindow;
        _graphicsDevice = graphicsDevice;
        WindowSurfaceOptions surfaceOptions = options.Value;

        SwapChain = CreateSwapChain(surfaceOptions);
        FrameSize = nativeWindow.FrameBufferSize.As<uint>();
    }

    internal void InitializePipeline(IRenderPipeline? pipeline)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_pipeline is not null)
            throw new InvalidOperationException("The window surface already has a render pipeline.");

        _pipeline = pipeline;

        try
        {
            _pipeline?.Initialize();
        }
        catch
        {
            _pipeline = null;
            pipeline?.Dispose();
            throw;
        }
    }

    public void Resize(Vector2D<uint> frameSize)
    {
        if (_disposed) return;

        FrameSize = frameSize;
        SwapChain.Resize(FrameSize.X, FrameSize.Y);
        _pipeline?.Resize(FrameSize.X, FrameSize.Y);
    }

    public void Render() => _pipeline?.Execute();

    public void Present()
    {
        SwapChain.Present();
        SwapChain.WaitForFrameLatency();
        SwapChain.WaitForFrameFence();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _pipeline?.Dispose();
            _pipeline = null;
        }
        finally
        {
            SwapChain.WaitForFrameFence();
            SwapChain.Dispose();
        }
    }

    private DXGISwapChain CreateSwapChain(WindowSurfaceOptions options)
    {
        DXGISwapChain swapChain = _graphicsDevice.CreateSwapChain
        (
            _graphicsDevice.DefaultCommandQueues[CommandListType.Direct],
            NativeWindow,
            new SwapChainDesc1
            {
                Format = Format.FormatB8G8R8A8Unorm,
                Stereo = false,
                SampleDesc = new SampleDesc(1, 0),
                Scaling = Scaling.None,
                BufferUsage = DXGI.UsageRenderTargetOutput,
                BufferCount = 2,
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Unspecified,
                Flags = (uint)SwapChainFlag.AllowTearing
            }
        );

        swapChain.VSync = options.VSync;
        swapChain.WaitForFrameLatency();
        swapChain.WaitForFrameFence();
        return swapChain;
    }
}
