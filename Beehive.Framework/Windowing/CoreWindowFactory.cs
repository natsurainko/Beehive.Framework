using Beehive.Framework.Graphics;
using Microsoft.Extensions.Logging;
using Silk.NET.Windowing;

namespace Beehive.Framework.Windowing;

public static partial class CoreWindowFactory
{
    public static IWindow CreateCoreWindow(IGraphicsBackendProvider backendProvider, WindowOptions windowOptions, ILogger? logger = null)
    {
        var requirements = backendProvider.GetWindowRequirements();
        windowOptions.API = requirements.WindowContextAPI;
        
        var coreWindow = Window.Create(windowOptions);
        logger?.LogCoreWindowCreated(backendProvider.Backend);
        return coreWindow;
    }
    
    [LoggerMessage(Level = LogLevel.Information, Message = "CoreWindow created with {graphicsBackend}.")]
    private static partial void LogCoreWindowCreated(this ILogger logger, GraphicsBackend graphicsBackend);
}
