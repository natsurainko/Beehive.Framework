using Beehive.Framework.Windowing;
using SDL3;

namespace Beehive.Framework.OpenGL.Helpers;

public static class NativeWindowHelper
{
    public static IntPtr CreateGLContext(this NativeWindow nativeWindow)
    {
        IntPtr glContext = SDL.GLCreateContext(nativeWindow.SdlHandle);
        if (glContext == IntPtr.Zero)
            throw new InvalidOperationException($"SDL_GL_CreateContext: {SDL.GetError()}");

        if (!SDL.GLMakeCurrent(nativeWindow.SdlHandle, glContext))
            throw new InvalidOperationException($"SDL_GL_MakeCurrent: {SDL.GetError()}");
        
        return glContext;
    }
    
    public static void SwapBuffer(this NativeWindow nativeWindow) => SDL.GLSwapWindow(nativeWindow.SdlHandle);
}
