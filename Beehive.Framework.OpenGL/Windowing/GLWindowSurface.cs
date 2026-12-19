using Beehive.Framework.Windowing;
using Beehive.Framework.Windowing.Sdl;
using SDL3;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Windowing;

public sealed class GLWindowSurface : IWindowSurface
{
    private readonly nint _windowHandle;
    private readonly nint _context;
    private bool _disposed;

    public Vector2D<uint> FrameSize { get; private set; }

    public GL GL { get; }

    public uint EmptyVertexArray { get; }

    public bool VSync
    {
        get
        {
            EnsureCurrentContext();
            SdlHelper.ThrowIfFailed(SDL.GLGetSwapInterval(out int interval));
            return interval != 0;
        }
        set
        {
            EnsureCurrentContext();
            SdlHelper.ThrowIfFailed(SDL.GLSetSwapInterval(value ? 1 : 0));
        }
    }

    internal GLWindowSurface(SdlSurfaceCreateInfo createInfo)
    {
        _windowHandle = createInfo.WindowHandle;
        FrameSize = createInfo.FrameSize;
        _context = SDL.GLCreateContext(_windowHandle);
        if (_context == 0)
            throw new InvalidOperationException($"SDL_GL_CreateContext failed: {SDL.GetError()}");

        try
        {
            SdlHelper.ThrowIfFailed(SDL.GLMakeCurrent(_windowHandle, _context));
            VSync = createInfo.VSync;

            GL = GL.GetApi(SDL.GLGetProcAddress);
            GL.Disable(EnableCap.DepthTest);
            GL.DepthFunc(DepthFunction.Less);
            GL.DepthMask(true);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
            GL.FrontFace(FrontFaceDirection.CW);
            GL.Disable(EnableCap.Blend);
            EmptyVertexArray = GL.CreateVertexArray();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void EnsureCurrentContext()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!SDL.IsMainThread() || SDL.GLGetCurrentContext() != _context)
            throw new InvalidOperationException("VSync requires the window's OpenGL context on the main thread.");
    }

    public void Resize(Vector2D<uint> frameSize) => FrameSize = frameSize;

    public void Present() => SdlHelper.ThrowIfFailed(SDL.GLSwapWindow(_windowHandle));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            using var gl = GL;
            if (EmptyVertexArray != 0)
                gl.DeleteVertexArray(EmptyVertexArray);
        }
        finally
        {
            SDL.GLDestroyContext(_context);
        }
    }
}
