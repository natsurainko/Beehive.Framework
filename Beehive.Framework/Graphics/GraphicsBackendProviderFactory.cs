using Beehive.Framework.Hosting.Options;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Graphics;

/// <summary>
/// 图形后端提供工厂，由框架内部使用
/// </summary>
/// <param name="backendProviders"></param>
/// <param name="options"></param>
internal sealed class GraphicsBackendProviderFactory(
    IEnumerable<IGraphicsBackendProvider> backendProviders,
    IOptions<GameApplicationOptions> options)
{
    private readonly GameApplicationOptions _options = options.Value;

    // 仅筛选目标图形后端提供
    private readonly IGraphicsBackendProvider[] _backendProviders = backendProviders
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
}
