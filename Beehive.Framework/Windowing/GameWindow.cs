namespace Beehive.Framework.Windowing;

public partial class GameWindow
{
    public NativeWindow NativeWindow { get; private set; } = null!;
    
    internal void Initialize(NativeWindow nativeWindow)
    {
        NativeWindow = nativeWindow;
        OnInitialized();
    }
}

public abstract partial class GameWindow
{
    protected virtual void OnInitialized() { }
}
