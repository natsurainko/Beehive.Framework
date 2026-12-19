using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Graphics;
using Beehive.Framework.Windowing;
using Beehive.Framework.Windowing.Sdl;
using SDL3;

namespace Beehive.Framework.Direct3D12.Windowing;

internal sealed class D3D12WindowSurfaceFactory(Func<D3D12GraphicsDevice> getDevice) : ISdlWindowSurfaceFactory
{
    public GraphicsBackend Backend => GraphicsBackend.Direct3D12;

    public IWindowSurface CreateSurface(SdlSurfaceCreateInfo createInfo)
    {
        uint properties = SDL.GetWindowProperties(createInfo.WindowHandle);
        nint hwnd = SDL.GetPointerProperty(properties, SDL.Props.WindowWin32HWNDPointer, 0);
        if (hwnd == 0) throw new InvalidOperationException($"The SDL window does not have a Win32 HWND: {SDL.GetError()}");

        return new D3D12WindowSurface(getDevice(), hwnd, createInfo.FrameSize, createInfo.VSync);
    }
}
