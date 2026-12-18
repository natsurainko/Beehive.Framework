using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Windowing;

public struct WindowOptions
{
    internal SDL.WindowFlags WindowFlags;
    
    public string Title { get; set; }

    public Vector2D<int> Size { get; set; }

    public bool IsHidden
    {
        get => (WindowFlags & SDL.WindowFlags.Hidden) != 0; 
        set => WindowFlags |= value ? SDL.WindowFlags.Hidden : 0;
    }
    public bool IsResizable 
    { 
        get => (WindowFlags & SDL.WindowFlags.Resizable) != 0;
        set => WindowFlags |= value ? SDL.WindowFlags.Resizable : 0;
    }

    public static readonly WindowOptions Default = new()
    {
        Title = "SDL3",
        Size = new Vector2D<int>(800, 600),
        IsHidden = false,
        IsResizable = true,
    };
}
