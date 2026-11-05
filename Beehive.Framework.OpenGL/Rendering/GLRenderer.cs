using Beehive.Framework.OpenGL.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Microsoft.Extensions.Logging;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace Beehive.Framework.OpenGL.Rendering;

public class GLRenderer(
    RenderPipelineProviderFactory providerFactory, 
    ILogger<GLRenderer> rendererLogger,
    ILogger<GLGraphicsDevice> deviceLogger) : IRenderer
{
    private bool _disposed = false;
    private GLGraphicsDevice? _graphicsDevice;
    private IRenderPipeline? _renderPipeline;
    private IWindow? _coreWindow;
    
    public void Initialize(IWindow coreWindow)
    {
        _graphicsDevice = new GLGraphicsDevice(coreWindow.CreateOpenGL(), deviceLogger);
        _renderPipeline = providerFactory.GetRenderPipelineProvider()?.CreateRenderPipeline();
        _coreWindow = coreWindow;
        
        if (_renderPipeline is null) return;
        _renderPipeline.Initialize();
        coreWindow.FramebufferResize += size => _renderPipeline.Resize((uint)size.X, (uint)size.Y);
    }

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        _renderPipeline?.Update(in gameUpdateTime);
    }

    public void Render()
    {
        _renderPipeline?.Execute();
    }

    public void Dispose()
    {
        if (_disposed) return;
        
        try
        {
            _renderPipeline?.Dispose();
            _graphicsDevice?.Dispose();
        }
        finally
        {
            _disposed = true;
        }
    }
}
