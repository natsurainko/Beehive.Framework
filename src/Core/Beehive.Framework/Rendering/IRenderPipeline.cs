namespace Beehive.Framework.Rendering;

/// <summary>
/// Renders frames without presenting them. The framework disposes the pipeline even if initialization fails.
/// </summary>
public interface IRenderPipeline : IDisposable
{
    /// <summary>
    /// Creates the resources and initializes the passes needed to render the first frame.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Executes the render passes for one frame, leaving presentation to the window surface.
    /// </summary>
    void Execute();

    /// <summary>
    /// Updates pipeline resources to match the actual pixel dimensions of the resized surface.
    /// </summary>
    void Resize(uint width, uint height);
}
