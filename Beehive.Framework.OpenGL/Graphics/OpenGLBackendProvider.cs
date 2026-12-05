using Beehive.Framework.Graphics;
using Beehive.Framework.OpenGL.Rendering;
using Beehive.Framework.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Silk.NET.Windowing;

namespace Beehive.Framework.OpenGL.Graphics;

public class OpenGLBackendProvider(IServiceProvider serviceProvider) : IGraphicsBackendProvider
{
    private static readonly GraphicsAPI DefaultGLGraphicsAPI = new
    (
        ContextAPI.OpenGL,
        ContextProfile.Core,
        ContextFlags.Default,
        new APIVersion(4, 6)
    );
    
    public GraphicsBackend Backend => GraphicsBackend.OpenGL;
    
    public WindowGraphicsRequirements GetWindowRequirements() => new()
    {
        WindowContextAPI = DefaultGLGraphicsAPI,
        // The swap-chain back buffer has no depth/stencil attachment; passes own their targets.
        PreferredDepthBufferBits = 0,
        PreferredStencilBufferBits = 0,
    };
    
    public IRenderer CreateRenderer() => ActivatorUtilities.CreateInstance<GLRenderer>(serviceProvider);

    public IGraphicsSurface CreateGraphicsSurface() => ActivatorUtilities.CreateInstance<GLGraphicsSurface>(serviceProvider);
}
