using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public sealed class NativeWindow : IDisposable
{
    private IntPtr _handle;
    private SDL.WindowFlags _flags;
    private bool _disposed;

    public IntPtr SdlHandle => _handle;

    public bool IsHidden => (_flags & SDL.WindowFlags.Hidden) != 0;
    public bool IsResizable => (_flags & SDL.WindowFlags.Resizable) != 0;
    public bool IsMinimized => (_flags & SDL.WindowFlags.Minimized) != 0;
    public bool IsMaximized => (_flags & SDL.WindowFlags.Maximized) != 0;
    public bool IsFullscreen => (_flags & SDL.WindowFlags.Fullscreen) != 0;
    public bool IsFocused => (_flags & SDL.WindowFlags.InputFocus) != 0;
    public bool IsOccluded => (_flags & SDL.WindowFlags.Occluded) != 0;

    public Vector2D<int> Size
    {
        get => SDL.GetWindowSize(_handle, out var w, out var h)
            ? new Vector2D<int>(w, h)
            : Vector2D<int>.Zero;
        set => SDL.SetWindowSize(_handle, value.X, value.Y);
    }

    public string Title
    {
        get => SDL.GetWindowTitle(_handle);
        set => SDL.SetWindowTitle(_handle, value);
    }

    public uint WindowId { get; }

    public Vector2D<int> FrameBufferSize { get; private set; }

    internal IWindowSurface? Surface { get; private set; }

    internal NativeWindow(IntPtr handle)
    {
        _handle = handle;
        _flags = SDL.GetWindowFlags(handle);

        WindowId = SDL.GetWindowID(handle);
        SDL.GetWindowSizeInPixels(_handle, out int width, out int height);
        FrameBufferSize = new Vector2D<int>(width, height);
    }

    internal void DoEvent(SDL.Event @event)
    {
        switch ((SDL.EventType)@event.Type)
        {
            // case SDL.EventType.WindowCloseRequested:
            //     break;
            case SDL.EventType.WindowPixelSizeChanged:
            {
                SDL.GetWindowSizeInPixels(_handle, out int width, out int height);
                FrameBufferSize = new Vector2D<int>(width, height);
                Surface?.Resize(FrameBufferSize.As<uint>());
            }
                break;
        }

        _flags = SDL.GetWindowFlags(_handle);
    }

    internal void AttachSurface(IWindowSurface surface)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NativeWindow));

        if (Surface is not null)
            throw new InvalidOperationException("The window already has a surface.");

        if (!ReferenceEquals(surface.NativeWindow, this))
            throw new ArgumentException("The surface belongs to another window.", nameof(surface));

        Surface = surface;
    }

    public void Show() => SDL.ShowWindow(_handle);
    public void Hide() => SDL.HideWindow(_handle);
    public void Focus() => SDL.RaiseWindow(_handle);
    public void Maximize() => SDL.MaximizeWindow(_handle);
    public void Minimize() => SDL.MinimizeWindow(_handle);
    public void Center() => SDL.SetWindowPosition(_handle, unchecked((int)SDL.WindowPosCentered()), unchecked((int)SDL.WindowPosCentered()));
    public void Close() => Dispose();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            Surface?.Dispose();
            Surface = null;
        }
        finally
        {
            if (_handle != IntPtr.Zero)
            {
                SDL.DestroyWindow(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }
}
