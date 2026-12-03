using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Beehive.Framework.OpenGL.Graphics;

public sealed class GLGraphicsSurface(GameApplicationOptions applicationOptions) : IGraphicsSurface
{
    private IGLContext? _glContext;
    private int _swapInterval;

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
        
        window.FramebufferResize += size =>
        {
            uint width = (uint)size.X;
            uint height = (uint)size.Y;
            FrameSize = new Vector2D<uint>(width, height);
            // renderer.RenderPipeline?.Resize(width, height);
        };
        
        VSync = applicationOptions.GraphicsSurfaceOptions.VSync;
        FrameSize = new Vector2D<uint>((uint)window.Size.X, (uint)window.Size.Y);
    }

    public void Present()
    {
        _glContext?.SwapInterval(_swapInterval);
        _glContext?.SwapBuffers();
    }
    
    public void Dispose() { }
}
