using Beehive.Framework.Graphics;

namespace Beehive.Framework.Rendering;

public interface IRenderPipelineProvider
{
    GraphicsBackend Backend { get; }

    IRenderPipeline CreateRenderPipeline();
}
