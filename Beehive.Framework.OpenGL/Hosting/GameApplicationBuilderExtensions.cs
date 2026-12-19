using Beehive.Framework.Hosting;
using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Windowing.Sdl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beehive.Framework.OpenGL.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder AddOpenGLBackend(this GameApplicationBuilder builder)
    {
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ISdlWindowSurfaceFactory, GLWindowSurfaceFactory>());
        return builder;
    }
}
