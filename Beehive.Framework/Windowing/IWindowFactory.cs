using Beehive.Framework.Graphics;

namespace Beehive.Framework.Windowing;

public interface IWindowFactory
{
    GraphicsBackend Backend { get; }
    
    NativeWindow CreateWindow(WindowOptions options);
    
    IWindowSurface CreateSurface(IntPtr sdlWindowHandle);
}
