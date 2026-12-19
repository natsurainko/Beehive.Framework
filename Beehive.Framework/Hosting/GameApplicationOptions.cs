using Beehive.Framework.Graphics;

namespace Beehive.Framework.Hosting;

/// <summary>
/// Configures the game application.
/// </summary>
public sealed class GameApplicationOptions
{
    /// <summary>
    /// Gets or sets the graphics backend. Defaults to <see cref="GraphicsBackend.None"/>.
    /// </summary>
    /// <remarks>
    /// Select a backend explicitly before running the application.
    /// </remarks>
    public GraphicsBackend GraphicsBackend { get; set; } = GraphicsBackend.None;
}
