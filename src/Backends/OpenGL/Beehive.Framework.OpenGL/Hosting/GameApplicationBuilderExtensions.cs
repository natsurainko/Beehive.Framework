using Beehive.Framework.Hosting;
using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beehive.Framework.OpenGL.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder<TApp> AddOpenGLBackend<TApp>(this GameApplicationBuilder<TApp> builder)
        where TApp : GameApplication
    {
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IWindowFactory, GLWindowFactory>());
        return builder;
    }
}
