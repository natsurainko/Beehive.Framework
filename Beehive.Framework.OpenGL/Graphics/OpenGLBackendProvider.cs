using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.OpenGL.Rendering;
using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Beehive.Framework.OpenGL.Graphics;

public sealed partial class OpenGLBackendProvider(
    IServiceProvider serviceProvider,
    ILogger<OpenGLBackendProvider> logger) : IGraphicsBackendProvider
{
    public GraphicsBackend Backend => GraphicsBackend.OpenGL;
    
    public IWindowSurface CreateWindowSurface()
    {
        GLWindowSurface windowSurface = ActivatorUtilities.CreateInstance<GLWindowSurface>(serviceProvider);
        GLWindowSurfaceCreated();
        return windowSurface;
    }

    public IRenderer CreateRenderer()
    {
        GLRenderer renderer = ActivatorUtilities.CreateInstance<GLRenderer>(serviceProvider);
        GLRendererCreated();
        return renderer;
    }
}

public sealed partial class OpenGLBackendProvider
{
    [LoggerMessage(Level = LogLevel.Information, Message = "IWindowSurface created with OpenGL backend.")]
    private partial void GLWindowSurfaceCreated();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "IRenderer created with OpenGL backend.")]
    private partial void GLRendererCreated();
}
