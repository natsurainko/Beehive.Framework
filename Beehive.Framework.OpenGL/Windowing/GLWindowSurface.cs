using Beehive.Framework.OpenGL.Helpers;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Options;
using SDL3;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Windowing;

public sealed class GLWindowSurface : IWindowSurface
{
    private bool _disposed;

    public NativeWindow NativeWindow { get; }

    public Vector2D<uint> FrameSize { get; private set; }
    
    public IntPtr GLContext { get; }

    public bool VSync
    {
        get => SDL.GLGetSwapInterval(out var swapInterval) && swapInterval > 0;
        set => SDL.GLSetSwapInterval(value ? 1 : 0);
    }

    public GLWindowSurface(IOptions<WindowSurfaceOptions> options)
    {
        WindowSurfaceOptions surfaceOptions = options.Value;

        NativeWindow = CreateNativeWindow(surfaceOptions);
        GLContext = NativeWindow.CreateGLContext();
        VSync = surfaceOptions.VSync;
        FrameSize = NativeWindow.FrameBufferSize.As<uint>();
    }

    public void Present() => NativeWindow.SwapBuffer();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        SDL.GLDestroyContext(GLContext);
        NativeWindow.Dispose();
    }

    public GL CreateGL() => GL.GetApi(SDL.GLGetProcAddress);

    private NativeWindow CreateNativeWindow(WindowSurfaceOptions options)
    {
        WindowOptions windowOptions = options.NativeWindowOptions;
        windowOptions.Flags |= SDL.WindowFlags.OpenGL;
        
        // 设置使用 OpenGL 4.6 Core Profile 的 GLContext
        SDL.GLSetAttribute(SDL.GLAttr.ContextMajorVersion, 4);
        SDL.GLSetAttribute(SDL.GLAttr.ContextMinorVersion, 6);
        SDL.GLSetAttribute(SDL.GLAttr.ContextProfileMask, (int)SDL.GLProfile.Core);
        
        NativeWindow nativeWindow = NativeWindow.Create(windowOptions);
        nativeWindow.FrameBufferResized += OnFrameBufferResized;
        
        return nativeWindow;
    }

    private void OnFrameBufferResized(Vector2D<int> size) => FrameSize = size.As<uint>();
}
