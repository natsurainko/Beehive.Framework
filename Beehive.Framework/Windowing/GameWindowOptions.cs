namespace Beehive.Framework.Windowing;

/// <summary>
/// Specifies the initial window and presentation settings.
/// </summary>
public sealed class GameWindowOptions
{
    public WindowOptions Window { get; set; } = WindowOptions.Default;

    public bool VSync { get; set; } = true;
}
