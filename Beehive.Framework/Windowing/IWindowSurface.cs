using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Beehive.Framework.Windowing;

public interface IWindowSurface : IDisposable
{
    IWindow NativeWindow { get; }
    
    Vector2D<uint> FrameSize { get; }
    
    bool VSync { get; set; }
    
    void Present();
}
