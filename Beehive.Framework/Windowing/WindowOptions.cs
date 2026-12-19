using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public struct WindowOptions
{
    public string Title { get; set; }

    public Vector2D<int> Size { get; set; }

    public bool IsHidden { get; set; }

    public bool IsResizable { get; set; }

    public static readonly WindowOptions Default = new()
    {
        Title = "SDL3",
        Size = new Vector2D<int>(800, 600),
        IsResizable = true,
    };
}
