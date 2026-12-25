using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Graphics;
using Beehive.Framework.Windowing;
using SDL3;

namespace Beehive.Framework.Metal.Windowing;

internal sealed class MetalWindowFactory(Func<MetalGraphicsDevice> getDevice) : IWindowFactory
{
    public GraphicsBackend Backend => GraphicsBackend.Metal;

    public NativeWindow CreateWindow(WindowOptions options)
    {
        options.Flags |= SDL.WindowFlags.Metal;
        
        return NativeWindow.CreateWindow(options);
    }

    public IWindowSurface CreateSurface(IntPtr sdlWindowHandle) => new MetalWindowSurface(getDevice(), sdlWindowHandle);
}
