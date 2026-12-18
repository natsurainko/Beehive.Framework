using Beehive.Framework.Direct3D12.Rendering;
using Beehive.Framework.Direct3D12.Windowing;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed partial class D3D12BackendProvider(
    IServiceProvider serviceProvider,
    ILogger<D3D12BackendProvider> logger) : IGraphicsBackendProvider
{
    public GraphicsBackend Backend => GraphicsBackend.Direct3D12;
    
    public IRenderer CreateRenderer()
    {
        D3D12Renderer renderer = ActivatorUtilities.CreateInstance<D3D12Renderer>(serviceProvider);
        D3D12RendererCreated();
        return renderer;
    }

    public IWindowSurface CreateWindowSurface()
    {
        D3D12WindowSurface windowSurface = ActivatorUtilities.CreateInstance<D3D12WindowSurface>(serviceProvider);
        D3D12WindowSurfaceCreated();
        return windowSurface;
    }
}

public sealed partial class D3D12BackendProvider
{
    [LoggerMessage(Level = LogLevel.Information, Message = "IWindowSurface created with D3D12 backend.")]
    private partial void D3D12WindowSurfaceCreated();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "IRenderer created with D3D12 backend.")]
    private partial void D3D12RendererCreated();
}
