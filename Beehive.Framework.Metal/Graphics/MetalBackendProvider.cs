using Beehive.Framework.Graphics;
using Beehive.Framework.Metal.Rendering;
using Beehive.Framework.Metal.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace Beehive.Framework.Metal.Graphics;

public sealed class MetalBackendProvider(IServiceProvider serviceProvider) : IGraphicsBackendProvider
{
    public GraphicsBackend Backend => GraphicsBackend.Metal;

    public IRenderer CreateRenderer()
        => ActivatorUtilities.CreateInstance<MetalRenderer>(serviceProvider);

    public IWindowSurface CreateWindowSurface()
        => ActivatorUtilities.CreateInstance<MetalWindowSurface>(serviceProvider);
}
