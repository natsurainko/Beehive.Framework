using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing.Sdl;

internal static class SdlWindowFactory
{
    internal static (NativeWindow Window, IWindowSurface Surface) Create(GameWindowOptions options, ISdlWindowSurfaceFactory factory)
    {
        var window = options.Window;
        SDL.WindowFlags flags = 0;
        if (window.IsHidden) flags |= SDL.WindowFlags.Hidden;
        if (window.IsResizable) flags |= SDL.WindowFlags.Resizable;
        factory.ConfigureWindow(ref flags);

        nint handle = SDL.CreateWindow(window.Title, window.Size.X, window.Size.Y, flags);
        if (handle == 0)
            throw new InvalidOperationException($"SDL_CreateWindow failed: {SDL.GetError()}");

        try
        {
            var nativeWindow = new NativeWindow(handle);
            var size = nativeWindow.FrameBufferSize;
            // The swap chain and pipeline need nonzero dimensions even if the window cannot draw yet.
            var frameSize = new Vector2D<uint>((uint)Math.Max(size.X, 1), (uint)Math.Max(size.Y, 1));
            var surface = factory.CreateSurface(new SdlSurfaceCreateInfo(handle, frameSize, options.VSync));
            return (nativeWindow, surface);
        }
        catch
        {
            SDL.DestroyWindow(handle);
            throw;
        }
    }
}
