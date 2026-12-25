using Beehive.Framework.Graphics;
using Beehive.Framework.Helpers;
using Beehive.Framework.Windowing;
using SDL3;

namespace Beehive.Framework.OpenGL.Windowing;

internal sealed class GLWindowFactory : IWindowFactory
{
    public GraphicsBackend Backend => GraphicsBackend.OpenGL;
    
    public NativeWindow CreateWindow(WindowOptions options)
    {
        options.Flags |= SDL.WindowFlags.OpenGL;
        
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextMajorVersion, 4));
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextMinorVersion, 6));
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextProfileMask, (int)SDL.GLProfile.Core));
        
        return NativeWindow.CreateWindow(options);
    }

    public IWindowSurface CreateSurface(IntPtr sdlWindowHandle) => new GLWindowSurface(sdlWindowHandle);
}
