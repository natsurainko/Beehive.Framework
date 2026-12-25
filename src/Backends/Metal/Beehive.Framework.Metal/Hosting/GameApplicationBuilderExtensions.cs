using Beehive.Framework.Hosting;
using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Metal.Windowing;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beehive.Framework.Metal.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder<TApp> AddMetalBackend<TApp>(this GameApplicationBuilder<TApp> builder)
        where TApp : GameApplication
    {
        builder.Services.TryAddSingleton<MetalGraphicsDevice>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IWindowFactory, MetalWindowFactory>(
            services => new MetalWindowFactory(() => services.GetRequiredService<MetalGraphicsDevice>())));
        return builder;
    }
}
