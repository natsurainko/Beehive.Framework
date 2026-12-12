using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;

namespace Beehive.Framework.Graphics;

public interface IGraphicsBackendProvider
{
    GraphicsBackend Backend { get; }
    
    IWindowSurface CreateWindowSurface();
    
    IRenderer CreateRenderer();
}
