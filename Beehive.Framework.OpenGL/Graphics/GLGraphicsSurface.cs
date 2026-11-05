using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Silk.NET.Core.Contexts;
using Silk.NET.Windowing;

namespace Beehive.Framework.OpenGL.Graphics;

public class GLGraphicsSurface(GameApplicationOptions applicationOptions) : IGraphicsSurface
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

    public void Initialize(IWindow window)
    {
        _glContext = window.GLContext ?? throw new NullReferenceException();
        if (!_glContext.IsCurrent)
            _glContext.MakeCurrent();
        
        VSync = applicationOptions.GraphicsSurfaceOptions.VSync;
    }

    public void Present()
    {
        _glContext?.SwapInterval(_swapInterval);
        _glContext?.SwapBuffers();
    }

    // public void Resize(uint width, uint height) { /* Empty */ }

    public void Dispose() { }
}
