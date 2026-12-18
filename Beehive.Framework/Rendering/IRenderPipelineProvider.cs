using Beehive.Framework.Graphics;
using Beehive.Framework.Windowing;

namespace Beehive.Framework.Rendering;

public interface IRenderPipelineProvider
{
    GraphicsBackend Backend { get; }

    IRenderPipeline CreateRenderPipeline(IWindowSurface windowSurface);
}
