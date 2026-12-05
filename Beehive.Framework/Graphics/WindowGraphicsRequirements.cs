using Silk.NET.Windowing;

namespace Beehive.Framework.Graphics;

public class WindowGraphicsRequirements
{
    public GraphicsAPI WindowContextAPI { get; init; }

    /// <summary>Preferred depth buffer bits of the window framebuffer; null leaves the platform default.</summary>
    public int? PreferredDepthBufferBits { get; init; }

    /// <summary>Preferred stencil buffer bits of the window framebuffer; null leaves the platform default.</summary>
    public int? PreferredStencilBufferBits { get; init; }
}
