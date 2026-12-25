using Beehive.Framework.OpenGL.Graphics;
using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering;

// ReSharper disable FieldCanBeMadeReadOnly.Global
// ReSharper disable MemberCanBePrivate.Global

public partial class GLRenderPipeline(IWindowSurface windowSurface) : IRenderPipeline
{
    protected readonly GLWindowSurface _windowSurface = (GLWindowSurface)windowSurface;
    protected readonly GL _gl = ((GLWindowSurface)windowSurface).GL;
    protected Vector2D<uint> _frameSize;

    private bool _initialized;
    private bool _disposed;

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
            throw new InvalidOperationException("The render pipeline is already initialized.");

        _initialized = true;
        _frameSize = _windowSurface.FrameSize;
        _gl.Viewport(0, 0, _frameSize.X, _frameSize.Y);

        GLGraphicsResourceFactory resourceFactory = new(_gl);

        InitializeResources();
        InitializePasses(resourceFactory);
    }

    public void Execute()
    {
        UploadResources();
        ExecutePasses();
    }

    public void Resize(uint width, uint height)
    {
        _frameSize = new Vector2D<uint>(width, height);
        _gl.Viewport(0, 0, width, height);

        width = Math.Max(width, 1);
        height = Math.Max(height, 1);

        ResizeResources(width, height);
        ResizePasses(width, height);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (!_initialized) return;

        try
        {
            DisposePasses();
        }
        finally
        {
            DisposeResources();
        }
    }

    protected virtual void InitializeResources() { }

    protected virtual void UploadResources() { }

    protected virtual void ResizeResources(uint width, uint height) { }

    protected virtual void DisposeResources() { }

    protected virtual void InitializePasses(GLGraphicsResourceFactory resourceFactory) { }

    protected virtual void ExecutePasses() { }

    protected virtual void ResizePasses(uint width, uint height) { }

    protected virtual void DisposePasses() { }
}
