using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Silk.NET.Direct3D12;
using Silk.NET.Windowing;

namespace Beehive.Framework.Direct3D12.Rendering;

public class D3D12Renderer(D3D12GraphicsDevice graphicsDevice, RenderPipelineProviderFactory providerFactory) : IRenderer
{
    private bool _disposed = false;
    
    public D3D12CommandQueue DirectCommandQueue { get; } = graphicsDevice.CreateCommandQueue(new CommandQueueDesc(CommandListType.Direct));
    
    public D3D12CommandQueue ComputeCommandQueue { get; } = graphicsDevice.CreateCommandQueue(new CommandQueueDesc(CommandListType.Compute));
    
    public D3D12CommandQueue CopyCommandQueue { get; } = graphicsDevice.CreateCommandQueue(new CommandQueueDesc(CommandListType.Copy));
    
    public IRenderPipeline? RenderPipeline { get; private set; }

    public void Initialize(IWindow _)
    {
        RenderPipeline = providerFactory.GetRenderPipelineProvider()?.CreateRenderPipeline();
        RenderPipeline?.Initialize();
    }

    public void Update(in GameUpdateTime gameUpdateTime) => RenderPipeline?.Update(in gameUpdateTime);

    public void Render() => RenderPipeline?.Execute();

    public void Dispose()
    {
        if (_disposed) return;
        
        try
        {
            DirectCommandQueue.Flush();
            
            RenderPipeline?.Dispose();
            DirectCommandQueue.Dispose();
            ComputeCommandQueue.Dispose();
            CopyCommandQueue.Dispose();
        }
        finally
        {
            _disposed = true;
        }
    }
}
