using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Metal.Graphics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beehive.Framework.Metal.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder AddMetalBackend(this GameApplicationBuilder builder)
    {
        builder.Services.TryAddSingleton<MetalGraphicsDevice>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IGraphicsBackendProvider, MetalBackendProvider>());
        return builder;
    }
}
