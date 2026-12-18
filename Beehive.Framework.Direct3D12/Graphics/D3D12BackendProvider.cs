using Beehive.Framework.Direct3D12.Windowing;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SDL3;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed partial class D3D12BackendProvider(
    IServiceProvider serviceProvider,
    ILogger<D3D12BackendProvider> logger) : IGraphicsBackendProvider
{
    public GraphicsBackend Backend => GraphicsBackend.Direct3D12;

    public void ConfigureNativeWindow(ref SDL.WindowFlags flags)
    {
        // D3D12 不需要额外的窗口属性
    }

    public IWindowSurface CreateWindowSurface(NativeWindow nativeWindow)
    {
        D3D12WindowSurface? windowSurface = null;

        try
        {
            windowSurface = ActivatorUtilities.CreateInstance<D3D12WindowSurface>(serviceProvider, nativeWindow);

            IRenderPipeline? renderPipeline = serviceProvider
                .GetRequiredService<BackendProviderResolver>()
                .GetRenderPipelineProvider()?
                .CreateRenderPipeline(windowSurface);

            windowSurface.InitializePipeline(renderPipeline);

            D3D12WindowSurfaceCreated();
            return windowSurface;
        }
        catch
        {
            windowSurface?.Dispose();
            throw;
        }
    }
}

public sealed partial class D3D12BackendProvider
{
    [LoggerMessage(Level = LogLevel.Information, Message = "IWindowSurface created with D3D12 backend.")]
    private partial void D3D12WindowSurfaceCreated();
}
