namespace Beehive.Framework.Windowing;

public abstract partial class GameWindow
{
    private NativeWindow _window = null!;
    private IWindowSurface _surface = null!;

    public NativeWindow NativeWindow => _window;

    public IWindowSurfaceProperties Surface => _surface;

    internal void Initialize(NativeWindow window, IWindowSurface surface)
    {
        _window = window;
        _surface = surface;
        
        OnInitialized();
    }
}

public abstract partial class GameWindow
{
    protected virtual void OnInitialized() { }
}
