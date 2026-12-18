using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public interface IWindowSurface : IDisposable
{
    NativeWindow NativeWindow { get; }

    Vector2D<uint> FrameSize { get; }

    bool VSync { get; set; }

    void Resize(Vector2D<uint> frameSize);

    void Render();

    void Present();
}
