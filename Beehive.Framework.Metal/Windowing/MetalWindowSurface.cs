using Beehive.Framework.Hosting.Options;
using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Windowing;
using Metal.NET;
using Microsoft.Extensions.Options;
using Silk.NET.Maths;
using Silk.NET.SDL;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Sdl;

namespace Beehive.Framework.Metal.Windowing;

public sealed unsafe class MetalWindowSurface : IWindowSurface
{
    public const MTLPixelFormat BackBufferFormat = MTLPixelFormat.BGRA8Unorm;
    private readonly MetalGraphicsDevice _device;
    private Sdl? _sdl;
    private void* _view;
    private CAMetalLayer _layer;
    private CAMetalDrawable _drawable;
    private NSAutoreleasePool _framePool;
    private bool _disposed;
    private bool _vsync;

    public IWindow NativeWindow { get; }
    public Vector2D<uint> FrameSize { get; private set; }
    public MTLTexture BackBuffer => !_drawable.IsNull ? _drawable.Texture
        : throw new InvalidOperationException("No Metal drawable is active.");

    public bool VSync
    {
        get => _vsync;
        set
        {
            _vsync = value;
            if (!_layer.IsNull) _layer.DisplaySyncEnabled = value;
        }
    }

    public MetalWindowSurface(MetalGraphicsDevice device, IOptions<WindowSurfaceOptions> options)
    {
        _device = device;
        _vsync = options.Value.VSync;
        var window = options.Value.NativeWindowOptions;
        window.API = GraphicsAPI.None;
        window.ShouldSwapAutomatically = false;
        FrameSize = window.Size.As<uint>();
        NativeWindow = Silk.NET.Windowing.Window.Create(window);
        NativeWindow.Load += Load;
    }

    private void Load()
    {
        using var pool = new NSAutoreleasePool();
        _sdl = SdlWindowing.GetExistingApi(NativeWindow) ?? throw new InvalidOperationException("Metal requires an SDL2 window.");
        var handle = SdlWindowing.GetHandle(NativeWindow);
        if (handle == null) throw new InvalidOperationException("Invalid SDL window handle.");
        _view = _sdl.MetalCreateView(handle);
        if (_view == null) throw new InvalidOperationException($"SDL_Metal_CreateView: {_sdl.GetErrorS()}");
        // The layer is borrowed from the SDL view. SDL also adjusts its drawableSize on resize.
        _layer = new CAMetalLayer((nint)_sdl.MetalGetLayer(_view));
        if (_layer.IsNull) throw new InvalidOperationException($"SDL_Metal_GetLayer: {_sdl.GetErrorS()}");
        _layer.Device = _device.Device;
        _layer.PixelFormat = BackBufferFormat;
        _layer.DisplaySyncEnabled = _vsync;
        RefreshFrameSize();
    }

    internal void RefreshFrameSize()
    {
        var size = _layer.DrawableSize;
        if (size.Width > 0 && size.Height > 0) FrameSize = new((uint)size.Width, (uint)size.Height);
    }

    internal bool BeginFrame()
    {
        _framePool = new NSAutoreleasePool();
        try
        {
            // Recycle the previous frame slot before asking Core Animation for a scarce drawable.
            _device.WaitForFrameSlot();
            var size = _layer.DrawableSize;
            if (size.Width > 0 && size.Height > 0)
                _drawable = _layer.NextDrawable();
            if (_drawable.IsNull)
            {
                EndFrame();
                return false;
            }

            _device.BeginFrame();
            // Silk's context-less FramebufferSize can be in points rather than pixels.
            var texture = _drawable.Texture;
            FrameSize = new((uint)texture.Width, (uint)texture.Height);
            return true;
        }
        catch
        {
            EndFrame();
            throw;
        }
    }

    public void Present()
    {
        // The game loop calls Present even if Render was skipped while minimized.
        if (_drawable.IsNull) return;

        try
        {
            _device.Submit(_drawable);
        }
        finally
        {
            EndFrame();
        }
    }

    internal void EndFrame()
    {
        _device.EndFrame();
        _drawable = default;
        if (!_framePool.IsNull) _framePool.Dispose();
        _framePool = default;
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        NativeWindow.Load -= Load;
        EndFrame();
        try
        {
            _device.WaitIdle();
        }
        finally
        {
            if (_view != null) _sdl!.MetalDestroyView(_view);
            _layer = default;
            NativeWindow.Dispose();
        }
    }
}
