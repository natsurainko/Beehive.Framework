using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Metal.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Metal.NET;
using Silk.NET.Maths;

namespace Beehive.Framework.Metal.Rendering;

public sealed class MetalRenderer(
    RenderPipelineProviderFactory pipelineProviderFactory,
    IWindowSurface windowSurface,
    MetalGraphicsDevice graphicsDevice) : IRenderer
{
    private readonly MetalWindowSurface _windowSurface = (MetalWindowSurface)windowSurface;
    private IRenderPipeline? _renderPipeline;
    private Vector2D<uint> _pipelineSize;

    public void Initialize()
    {
        using var pool = new NSAutoreleasePool();
        _pipelineSize = _windowSurface.FrameSize;
        _renderPipeline = pipelineProviderFactory.GetRenderPipelineProvider()?.CreateRenderPipeline();
        _renderPipeline?.Initialize();
    }

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        if (_renderPipeline is null) return;

        // Resize before pass updates so the camera projection uses the current aspect ratio.
        _windowSurface.RefreshFrameSize();
        ResizeIfNeeded(_renderPipeline, _windowSurface.FrameSize);
        _renderPipeline.Update(in gameUpdateTime);
    }

    public void Render()
    {
        if (_renderPipeline is null || !_windowSurface.BeginFrame()) return;

        try
        {
            // The acquired drawable is authoritative if the layer changed since Update.
            ResizeIfNeeded(_renderPipeline, _windowSurface.FrameSize);
            _renderPipeline.Execute();
        }
        catch
        {
            _windowSurface.EndFrame();
            throw;
        }
    }

    private void ResizeIfNeeded(IRenderPipeline renderPipeline, Vector2D<uint> frameSize)
    {
        if (_pipelineSize == frameSize) return;

        _pipelineSize = frameSize;
        renderPipeline.Resize(frameSize.X, frameSize.Y);
    }

    public void Dispose()
    {
        if (_renderPipeline is null) return;

        using var pool = new NSAutoreleasePool();
        try
        {
            graphicsDevice.WaitIdle();
        }
        finally
        {
            _renderPipeline.Dispose();
            _renderPipeline = null;
        }
    }
}
