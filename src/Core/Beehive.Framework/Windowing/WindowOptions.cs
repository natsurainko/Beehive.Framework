using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public struct WindowOptions
{
    public SDL.WindowFlags Flags { get; set; }

    public string Title { get; set; }

    public Vector2D<int> Size { get; set; }

    public bool IsHidden
    {
        get => (Flags & SDL.WindowFlags.Hidden) != 0;
        set
        {
            if (value)
                Flags |= SDL.WindowFlags.Hidden;
            else
                Flags &= ~SDL.WindowFlags.Hidden;
        }
    }

    public bool IsResizable
    {
        get => (Flags & SDL.WindowFlags.Resizable) != 0;
        set
        {
            if (value)
                Flags |= SDL.WindowFlags.Resizable;
            else
                Flags &= ~SDL.WindowFlags.Resizable;
        }
    }

    public static readonly WindowOptions Default = new()
    {
        Title = "SDL3",
        Size = new Vector2D<int>(800, 600),
        IsResizable = true,
    };
}
