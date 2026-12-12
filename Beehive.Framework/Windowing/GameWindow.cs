using Silk.NET.Windowing;

namespace Beehive.Framework.Windowing;

public partial class GameWindow
{
    private IWindow? _nativeWindow;
    
    internal void InitializeNativeWindow(IWindow nativeWindow)
    {
        _nativeWindow = nativeWindow;
        nativeWindow.Load += OnLoad;
    }
}

public abstract partial class GameWindow
{
    public string Title
    {
        get => _nativeWindow?.Title ?? string.Empty;
        set => _nativeWindow?.Title = value;
    }
    
    public void Show() => _nativeWindow?.IsVisible = true;
    
    public void Hide() => _nativeWindow?.IsVisible = false;

    public void Close() => _nativeWindow?.Close();
    
    public void Center() => _nativeWindow?.Center();
    
    protected virtual void OnLoad() { }
}
