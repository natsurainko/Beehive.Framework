using Beehive.Framework.OpenGL.Graphics;
using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering;

// ReSharper disable FieldCanBeMadeReadOnly.Global
// ReSharper disable MemberCanBePrivate.Global

public partial class GLRenderPipeline(
    IWindowSurface windowSurface,
    GLGraphicsDevice graphicsDevice) : IRenderPipeline
{
    protected readonly GLGraphicsDevice _graphicsDevice = graphicsDevice;
    protected readonly GLWindowSurface _windowSurface = (GLWindowSurface)windowSurface;

    protected GL _gl = graphicsDevice.GetGL();
    protected Vector2D<uint> _frameSize;

    private bool _disposed;

    public void Initialize()
    {
        _frameSize = _windowSurface.FrameSize;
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
