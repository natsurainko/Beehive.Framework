using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public interface IWindowSurface : IDisposable
{
    NativeWindow NativeWindow { get; }
    
    Vector2D<uint> FrameSize { get; }
    
    bool VSync { get; set; }
    
    void Present();
}
