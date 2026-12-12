using Beehive.Framework.Hosting.Options;
using Beehive.Framework.OpenGL.Graphics;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.SDL;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Sdl;

namespace Beehive.Framework.OpenGL.Windowing;

public sealed class GLWindowSurface : IWindowSurface
{
    private static readonly GraphicsAPI DefaultGLGraphicsAPI = new
    (
        ContextAPI.OpenGL,
        ContextProfile.Core,
        ContextFlags.Default,
        new APIVersion(4, 6)
    );

    private readonly GLGraphicsDevice _graphicsDevice;
    private readonly ILogger<GLWindowSurface> _logger;

    private IGLContext? _glContext;
    private Sdl? _sdl;
    private int? _appliedSwapInterval;
    private bool _disposed;

    public IWindow NativeWindow { get; }

    public Vector2D<uint> FrameSize { get; private set; }

    public bool VSync
    {
        get => NativeWindow.VSync;
        set => NativeWindow.VSync = value;
    }

    public GLWindowSurface(
        GLGraphicsDevice graphicsDevice,
        IOptions<WindowSurfaceOptions> options,
        ILogger<GLWindowSurface> logger)
    {
        _logger = logger;
        _graphicsDevice = graphicsDevice;
        WindowSurfaceOptions surfaceOptions = options.Value;

        FrameSize = surfaceOptions.NativeWindowOptions.Size.As<uint>();
        NativeWindow = CreateNativeWindow(surfaceOptions);
        NativeWindow.Load += OnNativeWindowLoaded;
        NativeWindow.FramebufferResize += OnFrameBufferResized;
    }

    public void Present()
    {
        if (_glContext is not { } context) return;

        // SDL leaves an error behind if swap interval control is unsupported.
        int swapInterval = VSync ? 1 : 0;
        if (_appliedSwapInterval != swapInterval)
        {
            _sdl?.ClearError();
            context.SwapInterval(swapInterval);

            string? error = _sdl?.GetErrorS();
            if (!string.IsNullOrEmpty(error))
                _logger.LogDebug("Swap interval control is unavailable ({Error}); the VSync request is ignored.", error);

            _sdl?.ClearError();
            _appliedSwapInterval = swapInterval;
        }

        context.SwapBuffers();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        NativeWindow.Load -= OnNativeWindowLoaded;
        NativeWindow.FramebufferResize -= OnFrameBufferResized;
        try
        {
            if (_glContext is { } context)
            {
                if (!context.IsCurrent)
                    context.MakeCurrent();

                _graphicsDevice.UnloadContext();
            }
        }
        finally
        {
            _glContext = null;
            _sdl = null;
            // The native window owns its GL context and releases it on disposal.
            NativeWindow.Dispose();
        }
    }

    private static IWindow CreateNativeWindow(WindowSurfaceOptions options)
    {
        WindowOptions windowOptions = options.NativeWindowOptions;
        windowOptions.API = DefaultGLGraphicsAPI;
        windowOptions.PreferredDepthBufferBits = 0;
        windowOptions.PreferredStencilBufferBits = 0;
        windowOptions.VSync = options.VSync;
        windowOptions.ShouldSwapAutomatically = false;

        return Silk.NET.Windowing.Window.Create(windowOptions);
    }

    private void OnNativeWindowLoaded()
    {
        _glContext = NativeWindow.GLContext ?? throw new InvalidOperationException("The window has no OpenGL context.");
        if (!_glContext.IsCurrent)
            _glContext.MakeCurrent();

        _graphicsDevice.LoadContext(_glContext);
        _sdl = SdlWindowing.GetExistingApi(NativeWindow);

        // Clear stale SDL errors from window creation before querying the framebuffer.
        string? staleError = _sdl?.GetErrorS();
        if (!string.IsNullOrEmpty(staleError))
            _logger.LogDebug("Discarding stale SDL error after window creation: {Error}", staleError);

        _sdl?.ClearError();
        FrameSize = NativeWindow.FramebufferSize.As<uint>();
        _appliedSwapInterval = null;
    }

    private void OnFrameBufferResized(Vector2D<int> size) => FrameSize = size.As<uint>();
}
