using Beehive.Framework.Graphics;

namespace Beehive.Framework.Rendering;

public interface IRenderPipelineProvider
{
    GraphicsBackend GraphicsBackend { get; }

    IRenderPipeline CreateRenderPipeline();
}
