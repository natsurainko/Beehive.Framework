using Beehive.Framework.Helpers;
using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public sealed class NativeWindow
{
    public IntPtr Handle { get; private set; }

    public uint WindowId { get; }

    private NativeWindow(IntPtr handle)
    {
        Handle = handle;
        WindowId = SDL.GetWindowID(handle);
    }
    
    private SDL.WindowFlags Flags => SDL.GetWindowFlags(Handle);

    public bool IsHidden => (Flags & SDL.WindowFlags.Hidden) != 0;
    public bool IsResizable => (Flags & SDL.WindowFlags.Resizable) != 0;
    public bool IsMinimized => (Flags & SDL.WindowFlags.Minimized) != 0;
    public bool IsMaximized => (Flags & SDL.WindowFlags.Maximized) != 0;
    public bool IsFullscreen => (Flags & SDL.WindowFlags.Fullscreen) != 0;
    public bool IsFocused => (Flags & SDL.WindowFlags.InputFocus) != 0;
    public bool IsOccluded => (Flags & SDL.WindowFlags.Occluded) != 0;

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
    
    internal void Destroy()
    {
        if (Handle == 0) return;
        SDL.DestroyWindow(Handle);
        Handle = 0;
    }
    
    public static NativeWindow CreateWindow(WindowOptions options)
    {
        IntPtr handle = SDL.CreateWindow(options.Title, options.Size.X, options.Size.Y, options.Flags);
        return handle == IntPtr.Zero 
            ? throw new InvalidOperationException($"SDL_CreateWindow failed: {SDL.GetError()}") 
            : new NativeWindow(handle);
    }
}
