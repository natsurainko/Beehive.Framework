using Beehive.Framework.Direct3D12.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Silk.NET.Windowing;

namespace Beehive.Framework.Direct3D12.Graphics;

public class D3D12BackendProvider(IServiceProvider serviceProvider) : IGraphicsBackendProvider
{
    public GraphicsBackend Backend => GraphicsBackend.Direct3D12;
    
    public WindowGraphicsRequirements GetWindowRequirements() => new()
    {
        WindowContextAPI = GraphicsAPI.None
    };
    
    public IRenderer CreateRenderer() => ActivatorUtilities.CreateInstance<D3D12Renderer>(serviceProvider);

    public IGraphicsSurface CreateGraphicsSurface() =>
        ActivatorUtilities.CreateInstance<D3D12GraphicsSurface>(serviceProvider,
            (D3D12Renderer)serviceProvider.GetRequiredService<IRenderer>());
}
