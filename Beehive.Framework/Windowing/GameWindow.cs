using Silk.NET.Windowing;

namespace Beehive.Framework.Windowing;

public abstract partial class GameWindow : IDisposable
{
    public IWindow CoreWindow { get; }

    public string Title
    {
        get => CoreWindow.Title;
        set => CoreWindow.Title = value;
    }
    
    protected GameWindow(IWindow window)
    {
        CoreWindow = window;
        CoreWindow.Load += OnLoad;
    }
    
    public void Show() => CoreWindow.IsVisible = true;
    
    public void Hide() => CoreWindow.IsVisible = false;

    public void Close() => CoreWindow.Close();
    
    public void Center() => CoreWindow.Center();

    public virtual void Dispose()
    {
        CoreWindow.Reset();
        CoreWindow.Dispose();
    }
}

public partial class GameWindow
{
    protected virtual void OnLoad() { }
}
