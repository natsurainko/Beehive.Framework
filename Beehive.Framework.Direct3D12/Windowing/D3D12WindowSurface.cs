using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Options;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Windowing;

public sealed class D3D12WindowSurface : IWindowSurface
{
    private readonly D3D12GraphicsDevice _graphicsDevice;
    
    private bool _disposed;
    
    public NativeWindow NativeWindow { get; }

    public DXGISwapChain SwapChain { get; }
    
    public Vector2D<uint> FrameSize { get; private set; }

    public bool VSync
    {
        get => SwapChain.VSync;
        set => SwapChain.VSync = value;
    }
    
    public D3D12WindowSurface(D3D12GraphicsDevice graphicsDevice, IOptions<WindowSurfaceOptions> options)
    {
        _graphicsDevice = graphicsDevice;
        WindowSurfaceOptions surfaceOptions = options.Value;
        
        NativeWindow = CreateNativeWindow(surfaceOptions);
        SwapChain = CreateSwapChain(surfaceOptions);
        FrameSize = NativeWindow.FrameBufferSize.As<uint>();
    }

    public void Present()
    {
        SwapChain.Present();
        SwapChain.WaitForFrameLatency();
        SwapChain.WaitForFrameFence();
    }

    public void Dispose()
    {
        if (_disposed) return;
        
        NativeWindow.FrameBufferResized -= OnFrameBufferResized;
        NativeWindow.Dispose();
        
        SwapChain.WaitForFrameFence();
        SwapChain.Dispose();
        
        _disposed = true;
    }

    private NativeWindow CreateNativeWindow(WindowSurfaceOptions options)
    {
        // D3D12 的窗口不需要对 WindowOptions 做修改
        NativeWindow nativeWindow = NativeWindow.Create(options.NativeWindowOptions);
        nativeWindow.FrameBufferResized += OnFrameBufferResized;
        
        return nativeWindow;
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
    
    private void OnFrameBufferResized(Vector2D<int> size)
    {
        FrameSize = size.As<uint>();
        SwapChain.Resize(FrameSize.X, FrameSize.Y);
    }
}
