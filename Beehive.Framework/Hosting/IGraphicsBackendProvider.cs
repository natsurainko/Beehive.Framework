using Beehive.Framework.Graphics;
using Beehive.Framework.Windowing;
using SDL3;

namespace Beehive.Framework.Hosting;

public interface IGraphicsBackendProvider
{
    GraphicsBackend Backend { get; }

    void ConfigureNativeWindow(ref SDL.WindowFlags flags);

    IWindowSurface CreateWindowSurface(NativeWindow nativeWindow);
}
