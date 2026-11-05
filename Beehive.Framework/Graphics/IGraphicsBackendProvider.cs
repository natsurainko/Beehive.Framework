using Beehive.Framework.Rendering;

namespace Beehive.Framework.Graphics;

public interface IGraphicsBackendProvider
{
    GraphicsBackend Backend { get; }
    
    WindowGraphicsRequirements GetWindowRequirements();

    IRenderer CreateRenderer();
    
    IGraphicsSurface CreateGraphicsSurface();
}
