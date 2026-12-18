using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Options;
using SDL3;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Windowing;

public sealed class GLWindowSurface : IWindowSurface
{
    private readonly GL _gl;
    private readonly uint _emptyVertexArray;

    private IRenderPipeline? _pipeline;
    private bool _disposed;

    public NativeWindow NativeWindow { get; }

    public Vector2D<uint> FrameSize { get; private set; }

    public IntPtr GLContext { get; }

    public GL GL => _gl;

    public uint EmptyVertexArray => _emptyVertexArray;

    public bool VSync
    {
        get => SDL.GLGetSwapInterval(out int swapInterval) && swapInterval > 0;
        set => SDL.GLSetSwapInterval(value ? 1 : 0);
    }

    public GLWindowSurface(NativeWindow nativeWindow, IOptions<WindowSurfaceOptions> options)
    {
        NativeWindow = nativeWindow;
        WindowSurfaceOptions surfaceOptions = options.Value;

        GLContext = CreateGLContext();
        
        _gl = GL.GetApi(SDL.GLGetProcAddress);
        _gl.Disable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Less);
        _gl.DepthMask(true);
        _gl.Enable(EnableCap.CullFace);
        _gl.CullFace(TriangleFace.Back);
        _gl.FrontFace(FrontFaceDirection.CW);
        _gl.Disable(EnableCap.Blend);
        
        _emptyVertexArray = _gl.CreateVertexArray();

        VSync = surfaceOptions.VSync;
        FrameSize = nativeWindow.FrameBufferSize.As<uint>();
    }

    internal void InitializePipeline(IRenderPipeline? pipeline)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_pipeline is not null)
            throw new InvalidOperationException("The window surface already has a render pipeline.");

        _pipeline = pipeline;

        try
        {
            _pipeline?.Initialize();
        }
        catch
        {
            _pipeline = null;
            pipeline?.Dispose();
            throw;
        }
    }

    public void Resize(Vector2D<uint> frameSize)
    {
        if (_disposed) return;

        FrameSize = frameSize;
        _pipeline?.Resize(FrameSize.X, FrameSize.Y);
    }

    public void Render() => _pipeline?.Execute();

    public void Present() => SDL.GLSwapWindow(NativeWindow.SdlHandle);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _pipeline?.Dispose();
            _pipeline = null;

            if (_emptyVertexArray != 0)
                _gl.DeleteVertexArray(_emptyVertexArray);
        }
        finally
        {
            _gl.Dispose();
            SDL.GLDestroyContext(GLContext);
        }
    }

    private IntPtr CreateGLContext()
    {
        IntPtr context = SDL.GLCreateContext(NativeWindow.SdlHandle);
        if (context == IntPtr.Zero)
            throw new InvalidOperationException($"SDL_GL_CreateContext failed: {SDL.GetError()}");

        if (SDL.GLMakeCurrent(NativeWindow.SdlHandle, context))
            return context;

        SDL.GLDestroyContext(context);
        throw new InvalidOperationException($"SDL_GL_MakeCurrent failed: {SDL.GetError()}");
    }
}
