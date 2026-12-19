using Beehive.Framework.Graphics;
using Beehive.Framework.Windowing;
using Beehive.Framework.Windowing.Sdl;
using SDL3;

namespace Beehive.Framework.OpenGL.Windowing;

internal sealed class GLWindowSurfaceFactory : ISdlWindowSurfaceFactory
{
    public GraphicsBackend Backend => GraphicsBackend.OpenGL;

    public void ConfigureWindow(ref SDL.WindowFlags flags)
    {
        flags |= SDL.WindowFlags.OpenGL;

        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextMajorVersion, 4));
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextMinorVersion, 6));
        SdlHelper.ThrowIfFailed(SDL.GLSetAttribute(SDL.GLAttr.ContextProfileMask, (int)SDL.GLProfile.Core));
    }

    public IWindowSurface CreateSurface(SdlSurfaceCreateInfo createInfo) => new GLWindowSurface(createInfo);
}
