using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing.Sdl;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Hosting;

internal sealed class BackendProviderResolver(
    IEnumerable<ISdlWindowSurfaceFactory> surfaceFactories,
    IEnumerable<IRenderPipelineProvider> pipelineProviders,
    IOptions<GameApplicationOptions> options)
{
    private readonly GraphicsBackend _targetBackend = options.Value.GraphicsBackend;
    
    /// <summary>
    /// Resolves exactly one surface factory and at most one pipeline provider before allocating window resources.
    /// </summary>
    internal (ISdlWindowSurfaceFactory SurfaceFactory, IRenderPipelineProvider? PipelineProvider) Resolve()
    {
        if (_targetBackend == GraphicsBackend.None)
            throw new InvalidOperationException("A graphics backend must be selected.");

        var factory = surfaceFactories.Where(f => f.Backend == _targetBackend).ToArray() switch
        {
            [] => throw new InvalidOperationException($"No window surface factory is registered for '{_targetBackend}'."),
            [var match] => match,
            _ => throw new InvalidOperationException($"Multiple window surface factories are registered for '{_targetBackend}'.")
        };

        var pipeline = pipelineProviders.Where(p => p.Backend == _targetBackend).ToArray() switch
        {
            [] => null,
            [var match] => match,
            _ => throw new InvalidOperationException($"Multiple render pipeline providers are registered for '{_targetBackend}'.")
        };

        return (factory, pipeline);
    }
}
