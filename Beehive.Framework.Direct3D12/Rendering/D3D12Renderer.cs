using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;

namespace Beehive.Framework.Direct3D12.Rendering;

public sealed class D3D12Renderer(
    RenderPipelineProviderFactory pipelineProviderFactory,
    IWindowSurface windowSurface) : IRenderer
{
    private bool _disposed;
    private IRenderPipeline? _renderPipeline;

    public void Initialize()
    {
        _renderPipeline = pipelineProviderFactory
            .GetRenderPipelineProvider()?
            .CreateRenderPipeline();
            
        if (_renderPipeline != null)
        {
            _renderPipeline.Initialize();
            windowSurface.NativeWindow.FramebufferResize += size => _renderPipeline.Resize((uint)size.X, (uint)size.Y);   
        }
    }

    public void Update(in GameUpdateTime gameUpdateTime) => _renderPipeline?.Update(in gameUpdateTime);

    public void Render() => _renderPipeline?.Execute();

    public void Dispose()
    {
        if (_disposed) return;
        
        _disposed = true;
        _renderPipeline?.Dispose();
    }
}
