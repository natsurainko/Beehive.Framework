using Beehive.Framework.Graphics;
using Beehive.Framework.Helpers;
using Beehive.Framework.Hosting;
using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SDL3;

namespace Beehive.Framework.OpenGL.Graphics;

public sealed partial class OpenGLBackendProvider(
    IServiceProvider serviceProvider,
    ILogger<OpenGLBackendProvider> logger) : IGraphicsBackendProvider
{
    public GraphicsBackend Backend => GraphicsBackend.OpenGL;

    public void ConfigureNativeWindow(ref SDL.WindowFlags flags)
    {
        flags |= SDL.WindowFlags.OpenGL;

        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextMajorVersion, 4));
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextMinorVersion, 6));
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextProfileMask, (int)SDL.GLProfile.Core));
    }

    public IWindowSurface CreateWindowSurface(NativeWindow nativeWindow)
    {
        GLWindowSurface? windowSurface = null;

        try
        {
            windowSurface = ActivatorUtilities.CreateInstance<GLWindowSurface>(serviceProvider, nativeWindow);

            IRenderPipeline? renderPipeline = serviceProvider
                .GetRequiredService<BackendProviderResolver>()
                .GetRenderPipelineProvider()?
                .CreateRenderPipeline(windowSurface);

            windowSurface.InitializePipeline(renderPipeline);

            GLWindowSurfaceCreated();
            return windowSurface;
        }
        catch
        {
            windowSurface?.Dispose();
            throw;
        }
    }
}

public sealed partial class OpenGLBackendProvider
{
    [LoggerMessage(Level = LogLevel.Information, Message = "IWindowSurface created with OpenGL backend.")]
    private partial void GLWindowSurfaceCreated();
}
