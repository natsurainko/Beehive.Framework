using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Metal.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Metal.NET;
using Silk.NET.Maths;

namespace Beehive.Framework.Metal.Rendering;

public abstract class MetalRenderPipeline(IWindowSurface windowSurface, MetalGraphicsDevice graphicsDevice) : IRenderPipeline
{
    protected readonly MetalGraphicsDevice GraphicsDevice = graphicsDevice;
    protected readonly MetalWindowSurface Surface = (MetalWindowSurface)windowSurface;

    private bool _disposed;

    public void Initialize()
    {
        InitializeResources(Surface.FrameSize);
        InitializePasses(new MetalGraphicsResourceFactory(GraphicsDevice.Device), Surface.FrameSize);
    }

    public void Update(in GameUpdateTime gameUpdateTime) => UpdatePasses(in gameUpdateTime);

    public void Execute()
    {
        if (!Surface.BeginFrame()) return;

        UploadResources();
        ExecutePasses(GraphicsDevice.Commands);
    }

    public void Resize(uint width, uint height)
    {
        ResizeResources(width, height);
        ResizePasses(width, height);
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        try
        {
            DisposePasses();
        }
        finally
        {
            DisposeResources();
        }
    }

    protected abstract void InitializeResources(Vector2D<uint> size);

    protected abstract void InitializePasses(MetalGraphicsResourceFactory factory, Vector2D<uint> size);

    protected abstract void UpdatePasses(in GameUpdateTime time);

    protected abstract void UploadResources();

    protected abstract void ExecutePasses(MTLCommandBuffer commandBuffer);

    protected abstract void ResizeResources(uint width, uint height);

    protected abstract void ResizePasses(uint width, uint height);

    protected abstract void DisposePasses();

    protected abstract void DisposeResources();
}
