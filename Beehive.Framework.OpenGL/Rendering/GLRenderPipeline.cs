using Beehive.Framework.Graphics;
using Beehive.Framework.OpenGL.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering;

/// <summary>
/// Base class of generated OpenGL render pipelines. Mirrors the lifecycle of the
/// Direct3D 12 pipeline while leaving GL state management to the generated passes.
/// </summary>
public partial class GLRenderPipeline(IGraphicsSurface graphicsSurface, IRenderer renderer) : IRenderPipeline
{
    protected readonly GLGraphicsSurface _graphicsSurface = (GLGraphicsSurface)graphicsSurface;
    protected readonly GLRenderer _renderer = (GLRenderer)renderer;

    protected GL _gl = null!;
    protected GLGraphicsDevice _graphicsDevice = null!;
    protected Vector2D<uint> _frameSize;

    private bool _disposed;

    public void Initialize()
    {
        _graphicsDevice = _renderer.GraphicsDevice
            ?? throw new InvalidOperationException("The OpenGL graphics device has not been created.");

        _gl = _graphicsDevice.GetGL();
        _frameSize = _graphicsSurface.FrameSize;
        _gl.Viewport(0, 0, _frameSize.X, _frameSize.Y);

        GLGraphicsResourceFactory resourceFactory = new(_gl);

        InitializeResources();
        InitializePasses(resourceFactory);
    }

    public void Update(in GameUpdateTime gameUpdateTime) => UpdatePasses(in gameUpdateTime);

    public void Execute()
    {
        UploadResources();
        ExecutePasses();
    }

    public void Resize(uint width, uint height)
    {
        _frameSize = new Vector2D<uint>(width, height);
        _gl.Viewport(0, 0, width, height);

        ResizeResources(width, height);
        ResizePasses(width, height);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        DisposePasses();
        DisposeResources();
    }

    protected virtual void InitializeResources() { }

    protected virtual void UploadResources() { }

    protected virtual void ResizeResources(uint width, uint height) { }

    protected virtual void DisposeResources() { }

    protected virtual void InitializePasses(GLGraphicsResourceFactory resourceFactory) { }

    protected virtual void UpdatePasses(in GameUpdateTime gameUpdateTime) { }

    protected virtual void ExecutePasses() { }

    protected virtual void ResizePasses(uint width, uint height) { }

    protected virtual void DisposePasses() { }
}
