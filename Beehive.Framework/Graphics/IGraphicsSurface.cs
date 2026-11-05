using Microsoft.Extensions.Logging;
using Silk.NET.Windowing;

namespace Beehive.Framework.Graphics;

public interface IGraphicsSurface : IDisposable
{
    bool VSync { get; set; }
    
    void Initialize(IWindow window);
    
    void Present();
    
    // void Resize(uint width, uint height);
}

public static partial class GraphicsSurfaceFactory
{
    public static IGraphicsSurface CreateGraphicsSurface(IGraphicsBackendProvider backendProvider, ILogger? logger = null)
    {
        var graphicsSurface = backendProvider.CreateGraphicsSurface();
        logger?.LogSurfaceCreated(backendProvider.Backend);
        return graphicsSurface;
    }
    
    [LoggerMessage(Level = LogLevel.Information, Message = "GraphicsSurface created with {graphicsBackend}.")]
    private static partial void LogSurfaceCreated(this ILogger logger, GraphicsBackend graphicsBackend);
}
