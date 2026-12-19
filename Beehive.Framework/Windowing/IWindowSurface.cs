using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

/// <summary>
/// Represents a presentation surface implemented by the graphics backend and owned by the framework.
/// </summary>
public interface IWindowSurface : IDisposable
{
    Vector2D<uint> FrameSize { get; }

    bool VSync { get; set; }

    /// <summary>
    /// Resizes the presentation target and updates <see cref="FrameSize"/> to its actual pixel dimensions.
    /// </summary>
    void Resize(Vector2D<uint> frameSize);

    /// <summary>
    /// Presents the current frame to the window.
    /// </summary>
    void Present();
}
