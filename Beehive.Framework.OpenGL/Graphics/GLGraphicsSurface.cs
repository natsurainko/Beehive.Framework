using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Microsoft.Extensions.Logging;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.SDL;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Sdl;

namespace Beehive.Framework.OpenGL.Graphics;

public sealed class GLGraphicsSurface(
    GameApplicationOptions applicationOptions,
    ILogger<GLGraphicsSurface> logger) : IGraphicsSurface
{
    private IGLContext? _glContext;
    private Sdl? _sdl;
    private int _swapInterval;
    private int? _appliedSwapInterval;

    public bool VSync
    {
        get;
        set
        {
            field = value;
            _swapInterval = value ? 1 : 0;
        }
    }

    public Vector2D<uint> FrameSize { get; private set; }

    public void Initialize(IWindow window)
    {
        _glContext = window.GLContext ?? throw new NullReferenceException();
        if (!_glContext.IsCurrent)
            _glContext.MakeCurrent();

        _sdl = SdlWindowing.GetExistingApi(window);

        window.FramebufferResize += size =>
        {
            uint width = (uint)size.X;
            uint height = (uint)size.Y;
            FrameSize = new Vector2D<uint>(width, height);
            // renderer.RenderPipeline?.Resize(width, height);
        };

        VSync = applicationOptions.GraphicsSurfaceOptions.VSync;
        FrameSize = new Vector2D<uint>((uint)window.Size.X, (uint)window.Size.Y);

        // Window/context creation can leave a stale SDL error behind; Silk.NET
        // throws on any pending error when it queries the framebuffer size.
        string? staleError = _sdl?.GetErrorS();
        if (!string.IsNullOrEmpty(staleError))
            logger.LogDebug("Discarding stale SDL error after window creation: {Error}", staleError);

        _sdl?.ClearError();
    }

    public void Present()
    {
        // Apply the swap interval only when it changes. On compositors without
        // swap-control support SDL_GL_SetSwapInterval fails and leaves an error in
        // SDL's global state, which would later make a window resize throw.
        if (_appliedSwapInterval != _swapInterval)
        {
            _sdl?.ClearError();
            _glContext?.SwapInterval(_swapInterval);

            string? error = _sdl?.GetErrorS();
            if (!string.IsNullOrEmpty(error))
                logger.LogDebug("Swap interval control is unavailable ({Error}); the VSync request is ignored.", error);

            _sdl?.ClearError();
            _appliedSwapInterval = _swapInterval;
        }

        _glContext?.SwapBuffers();
    }
    
    public void Dispose() { }
}
