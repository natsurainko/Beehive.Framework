using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Runtime;
using Microsoft.Extensions.Logging;
using Silk.NET.Windowing;

namespace Beehive.Framework.Rendering;

public interface IRenderer : IDisposable, IGameUpdate
{
    void Initialize(IWindow coreWindow);
    
    void Render();
}

public static partial class RendererFactory
{
    public static IRenderer CreateRenderer(IGraphicsBackendProvider backendProvider, ILogger? logger = null)
    {
        var renderer = backendProvider.CreateRenderer();
        logger?.LogRendererCreated(backendProvider.Backend);
        return renderer;
    }
    
    [LoggerMessage(Level = LogLevel.Information, Message = "Renderer created with {graphicsBackend}.")]
    private static partial void LogRendererCreated(this ILogger logger, GraphicsBackend graphicsBackend);
}

public sealed class RenderPipelineProviderFactory(
    IEnumerable<IRenderPipelineProvider> pipelineProviders, GameApplicationOptions applicationOptions)
{
    public IRenderPipelineProvider? GetRenderPipelineProvider()
    {
        var matches = pipelineProviders
            .Where(provider => provider.GraphicsBackend == applicationOptions.GraphicsBackend)
            .ToArray();

        return matches.Length switch
        {
            0 => null,
            > 1 => throw new InvalidOperationException($"Multiple graphics backend providers are registered for '{applicationOptions.GraphicsBackend}'."),
            _ => matches[0]
        };
    }
}
