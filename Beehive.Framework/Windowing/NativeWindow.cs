using Beehive.Framework.Windowing.Sdl;
using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

/// <summary>
/// Provides access to a native window that the framework creates and destroys.
/// </summary>
public sealed class NativeWindow
{
    private nint _handle;
    private volatile bool _closeRequested;

    private nint Handle => _handle != 0 ? _handle : throw new ObjectDisposedException(nameof(NativeWindow));
    private SDL.WindowFlags Flags => SDL.GetWindowFlags(Handle);

    public bool IsHidden => (Flags & SDL.WindowFlags.Hidden) != 0;
    public bool IsResizable => (Flags & SDL.WindowFlags.Resizable) != 0;
    public bool IsMinimized => (Flags & SDL.WindowFlags.Minimized) != 0;
    public bool IsMaximized => (Flags & SDL.WindowFlags.Maximized) != 0;
    public bool IsFullscreen => (Flags & SDL.WindowFlags.Fullscreen) != 0;
    public bool IsFocused => (Flags & SDL.WindowFlags.InputFocus) != 0;
    public bool IsOccluded => (Flags & SDL.WindowFlags.Occluded) != 0;

    /// <summary>
    /// Gets or sets the client area size in logical window coordinates, which may differ from pixels on high-DPI displays.
    /// </summary>
    public Vector2D<int> Size
    {
        get
        {
            SdlHelper.ThrowIfFailed(SDL.GetWindowSize(Handle, out int width, out int height));
            return new Vector2D<int>(width, height);
        }
        set => SdlHelper.ThrowIfFailed(SDL.SetWindowSize(Handle, value.X, value.Y));
    }

    public string Title
    {
        get => SDL.GetWindowTitle(Handle);
        set => SdlHelper.ThrowIfFailed(SDL.SetWindowTitle(Handle, value));
    }

    public uint WindowId { get; }

    /// <summary>
    /// Gets the last reported size of the window's client area in pixels.
    /// </summary>
    public Vector2D<int> FrameBufferSize { get; private set; }

    internal bool IsCloseRequested => _closeRequested;

    internal bool CanDraw => FrameBufferSize is { X: > 0, Y: > 0 } &&
        (Flags & (SDL.WindowFlags.Hidden | SDL.WindowFlags.Minimized)) == 0;

    internal NativeWindow(nint handle)
    {
        _handle = handle;
        WindowId = SDL.GetWindowID(handle);
        RefreshFrameBufferSize();
    }

    internal void RefreshFrameBufferSize()
    {
        SdlHelper.ThrowIfFailed(SDL.GetWindowSizeInPixels(Handle, out int width, out int height));
        FrameBufferSize = new Vector2D<int>(width, height);
    }

    public void Show() => SDL.ShowWindow(Handle);
    public void Hide() => SDL.HideWindow(Handle);
    public void Focus() => SDL.RaiseWindow(Handle);
    public void Maximize() => SDL.MaximizeWindow(Handle);
    public void Minimize() => SDL.MinimizeWindow(Handle);

    public void Center()
    {
        int centered = unchecked((int)SDL.WindowPosCentered());
        SDL.SetWindowPosition(Handle, centered, centered);
    }

    /// <summary>
    /// Requests that the window close. The framework releases its resources after the main loop exits.
    /// </summary>
    public void Close() => _closeRequested = true;

    internal void Destroy()
    {
        if (_handle == 0) return;
        SDL.DestroyWindow(_handle);
        _handle = 0;
    }
}
