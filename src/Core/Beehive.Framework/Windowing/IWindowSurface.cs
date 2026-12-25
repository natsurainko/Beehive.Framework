using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public interface IWindowSurfaceProperties
{
    Vector2D<uint> FrameSize { get; }

    bool VSync { get; set; }
}

public interface IWindowSurface : IWindowSurfaceProperties, IDisposable
{
    void Resize(uint width, uint height);

    void Present();
}
