using Beehive.Framework.Rendering;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Hosting;

public sealed class BackendProviderResolver(
    IEnumerable<IGraphicsBackendProvider> backendProviders,
    IEnumerable<IRenderPipelineProvider> pipelineProviders,
    IOptions<GameApplicationOptions> options)
{
    private readonly GameApplicationOptions _options = options.Value;

    // 仅筛选目标图形后端提供
    private readonly IGraphicsBackendProvider[] _backendProviders = backendProviders
        .Where(provider => provider.Backend == options.Value.GraphicsBackend)
        .ToArray();

    // 仅筛选目标图形后端提供
    private readonly IRenderPipelineProvider[] _pipelineProviders = pipelineProviders
        .Where(provider => provider.Backend == options.Value.GraphicsBackend)
        .ToArray();
    
    /// <summary>
    /// 返回目标图形后端提供
    /// </summary>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException">当不满足有且仅有一个目标图形后端时，将抛出该异常</exception>
    public IGraphicsBackendProvider GetBackendProvider() => _backendProviders.Length switch
    {
        0 => throw new InvalidOperationException($"No graphics backend provider is registered for '{_options.GraphicsBackend}'."),
        > 1 => throw new InvalidOperationException($"Multiple graphics backend providers are registered for '{_options.GraphicsBackend}'."),
        _ => _backendProviders[0],
    };
    
    /// <summary>
    /// 返回目标图形后端提供
    /// </summary>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException">当有多个目标图形后端时，将抛出该异常</exception>
    public IRenderPipelineProvider? GetRenderPipelineProvider() => _pipelineProviders.Length switch
    {
        0 => null,
        > 1 => throw new InvalidOperationException($"Multiple graphics backend providers are registered for '{_options.GraphicsBackend}'."),
        _ => _pipelineProviders[0]
    };
}
