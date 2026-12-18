namespace Beehive.Framework.Windowing;

public partial class GameWindow
{
    protected NativeWindow NativeWindow = null!;
    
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
