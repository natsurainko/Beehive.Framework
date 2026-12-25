using Beehive.Framework.Graphics;
using Beehive.Framework.Windowing;

namespace Beehive.Framework.Rendering;

public interface IRenderPipelineProvider
{
    GraphicsBackend Backend { get; }

    /// <summary>
    /// Creates a pipeline for a compatible surface. The framework initializes and disposes the pipeline.
    /// </summary>
    /// <param name="windowSurface">The surface to render to. The pipeline must not dispose it.</param>
    IRenderPipeline CreateRenderPipeline(IWindowSurface windowSurface);
}
