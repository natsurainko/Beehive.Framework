using Beehive.Framework.Graphics;
using Beehive.Framework.Runtime;

namespace Beehive.Framework.Hosting;

public class GameApplicationOptions(GraphicsBackend graphicsBackend)
{
    public GraphicsBackend GraphicsBackend { get; init; } = graphicsBackend;

    public GameLoopOptions GameLoopOptions { get; init; } = new();
    
    public GraphicsSurfaceOptions GraphicsSurfaceOptions { get; init; } = new();
}
