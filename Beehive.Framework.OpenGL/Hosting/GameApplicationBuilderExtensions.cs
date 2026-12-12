using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.OpenGL.Graphics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beehive.Framework.OpenGL.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder AddOpenGLBackend(this GameApplicationBuilder builder)
    {
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IGraphicsBackendProvider, OpenGLBackendProvider>());
        builder.Services.AddSingleton<GLGraphicsDevice>();
        
        return builder;
    }
}
