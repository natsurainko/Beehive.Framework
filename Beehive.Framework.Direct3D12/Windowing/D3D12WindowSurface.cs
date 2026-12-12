using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Hosting.Options;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Options;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Beehive.Framework.Direct3D12.Windowing;

public sealed class D3D12WindowSurface : IWindowSurface
{
    private readonly D3D12GraphicsDevice _graphicsDevice;
    
    private bool _disposed;
    
    public IWindow NativeWindow { get; }

    public DXGISwapChain SwapChain { get; private set; } = null!;
    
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
        
        FrameSize = surfaceOptions.NativeWindowOptions.Size.As<uint>();
        NativeWindow = CreateNativeWindow(surfaceOptions);
        NativeWindow.Load += OnNativeWindowLoaded;
        NativeWindow.FramebufferResize += OnFrameBufferResized;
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
        
        NativeWindow.Load -= OnNativeWindowLoaded;
        NativeWindow.FramebufferResize -= OnFrameBufferResized;
        NativeWindow.Dispose();
        
        SwapChain.WaitForFrameFence();
        SwapChain.Dispose();
        
        _disposed = true;
    }

    private IWindow CreateNativeWindow(WindowSurfaceOptions options)
    {
        // D3D12 的窗口不使用 Silk.NET 提供的 GL/VK API
        WindowOptions windowOptions = options.NativeWindowOptions;
        windowOptions.API = GraphicsAPI.None;
        windowOptions.VSync = options.VSync;
        
        return Window.Create(windowOptions);
    }

    private void OnNativeWindowLoaded()
    {
        // SwapChain 需要在 Window Handle Loaded 后才能被创建
        SwapChain = _graphicsDevice.CreateSwapChain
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

        SwapChain.WaitForFrameLatency();
        SwapChain.WaitForFrameFence();
    }
    
    private void OnFrameBufferResized(Vector2D<int> size)
    {
        FrameSize = size.As<uint>();
        SwapChain.Resize(FrameSize.X, FrameSize.Y);
    }
}
