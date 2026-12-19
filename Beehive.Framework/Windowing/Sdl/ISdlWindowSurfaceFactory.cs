using Beehive.Framework.Graphics;
using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing.Sdl;

/// <summary>
/// Supplies the graphics backend with the settings needed to create a window surface.
/// </summary>
/// <param name="WindowHandle">The framework-owned SDL window handle. The backend must not destroy it.</param>
/// <param name="FrameSize">The initial size of the presentation target in pixels.</param>
/// <param name="VSync">Whether to enable vertical synchronization initially.</param>
public readonly record struct SdlSurfaceCreateInfo(nint WindowHandle, Vector2D<uint> FrameSize, bool VSync);

/// <summary>
/// Creates presentation surfaces for SDL windows using a specific graphics backend.
/// </summary>
public interface ISdlWindowSurfaceFactory
{
    GraphicsBackend Backend { get; }

    /// <summary>
    /// Sets the backend's required window flags and context attributes before SDL creates the window.
    /// </summary>
    void ConfigureWindow(ref SDL.WindowFlags flags) { }

    /// <summary>
    /// Creates a surface for the existing SDL window and transfers ownership of the surface to the framework.
    /// </summary>
    IWindowSurface CreateSurface(SdlSurfaceCreateInfo createInfo);
}
