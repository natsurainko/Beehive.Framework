using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;

namespace Beehive.Framework.Hosting;

public interface IGraphicsBackendProvider
{
    GraphicsBackend Backend { get; }
    
    IWindowSurface CreateWindowSurface();
    
    IRenderer CreateRenderer();
}
