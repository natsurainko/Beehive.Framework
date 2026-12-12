using Beehive.Framework.Hosting.Options;
using Beehive.Framework.Runtime;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Rendering;

public interface IRenderPipeline : IDisposable, IGameUpdate
{
    void Initialize();
    
    void Execute();
    
    void Resize(uint width, uint height);
}

public sealed class RenderPipelineProviderFactory(
    IEnumerable<IRenderPipelineProvider> pipelineProviders,
    IOptions<GameApplicationOptions> options)
{
    private readonly GameApplicationOptions _options = options.Value;

    // 仅筛选目标图形后端提供
    private readonly IRenderPipelineProvider[] _pipelineProviders = pipelineProviders
        .Where(provider => provider.Backend == options.Value.GraphicsBackend)
        .ToArray();
    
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
