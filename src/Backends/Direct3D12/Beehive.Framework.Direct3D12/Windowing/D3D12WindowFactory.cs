using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Graphics;
using Beehive.Framework.Helpers;
using Beehive.Framework.Windowing;
using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Windowing;

internal sealed class D3D12WindowFactory(Func<D3D12GraphicsDevice> getDevice) : IWindowFactory
{
    public GraphicsBackend Backend => GraphicsBackend.Direct3D12;

    public NativeWindow CreateWindow(WindowOptions options)
    {
        // D3D12 doesn't need any changes to SDL.WindowFlags, so just create it directly
        return NativeWindow.CreateWindow(options);
    }

    public IWindowSurface CreateSurface(IntPtr sdlWindowHandle)
    {
        var properties = SDL.GetWindowProperties(sdlWindowHandle);
        var hwnd = SDL.GetPointerProperty(properties, SDL.Props.WindowWin32HWNDPointer, 0);
        if (hwnd == IntPtr.Zero)
            throw new InvalidOperationException($"The SDL window does not have a Win32 HWND: {SDL.GetError()}");

        // Get the SDL window's pixel size and clamp it to at least 1 pixel,
        // because any size smaller than 1 pixel will make SwapChain creation fail
        SdlHelper.ThrowIfFailed(SDL.GetWindowSizeInPixels(sdlWindowHandle, out var w, out var h));
        var frameSize = new Vector2D<int>(Math.Max(w, 1),  Math.Max(h, 1)).As<uint>();
        
        return new D3D12WindowSurface(getDevice(), hwnd, frameSize);
    }
}
