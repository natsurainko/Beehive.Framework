using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public abstract partial class GameWindow
{
    private NativeWindow? _window;
    private IWindowSurface? _surface;

    public NativeWindow NativeWindow => _window ?? throw new InvalidOperationException("The game window is not active.");

    private IWindowSurface Surface => _surface ?? throw new InvalidOperationException("The game window is not active.");

    /// <summary>
    /// Gets the presentation target size in pixels. While minimized, the window retains the last valid size.
    /// </summary>
    public Vector2D<uint> FrameSize => Surface.FrameSize;

    /// <summary>
    /// Gets or sets whether vertical synchronization is enabled. Access this property on the game thread.
    /// </summary>
    public bool VSync
    {
        get => Surface.VSync;
        set => Surface.VSync = value;
    }

    internal void Bind(NativeWindow window, IWindowSurface surface)
    {
        _window = window;
        _surface = surface;
    }

    internal void NotifyInitialized() => OnInitialized();

    internal void Unbind()
    {
        _window = null;
        _surface = null;
    }
}

public abstract partial class GameWindow
{
    /// <summary>
    /// Called when the window, its surface, and the optional render pipeline are ready.
    /// </summary>
    protected virtual void OnInitialized() { }
}
