using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Beehive.Framework.Windowing.Sdl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Beehive.Framework.Hosting;

public partial class GameApplication
{
    private readonly CancellationTokenSource _shutdownSource = new();
    
    private bool _runRequested;
    private bool _hostStarted;
    
    private WindowSession? _mainWindow;
    private GameLoop? _gameLoop;

    public IHost Host { get; internal set; } = null!;

    public IServiceProvider Services => Host.Services;

    /// <summary>
    /// Starts the host and runs the game loop until the application exits. Each instance can run only once.
    /// </summary>
    public void Run(string[]? args = null)
    {
        if (_runRequested) throw new InvalidOperationException("The application has already run.");
        _runRequested = true;

        using (_shutdownSource)
        using (Host)
        {
            SdlApplicationRunner runner = new(Launch, Iterate, Stop, _shutdownSource.Token);
            runner.Run(args);
        }
    }

    /// <summary>
    /// Requests shutdown. The main thread releases window and graphics resources after the current callback returns.
    /// </summary>
    public void Shutdown() => _shutdownSource.Cancel();

    private NativeWindow? Launch()
    {
        Host.StartAsync().GetAwaiter().GetResult();
        _hostStarted = true;
        
        var lifetime = Services.GetRequiredService<IHostApplicationLifetime>();
        lifetime.ApplicationStopping.Register(Shutdown);
        
        if (_shutdownSource.IsCancellationRequested) return null;

        // Own the session outside DI so we can destroy the window before SDL quits and the host disposes the graphics device.
        _mainWindow = ActivatorUtilities.CreateInstance<WindowSession>(Services);
        if (_shutdownSource.IsCancellationRequested || _mainWindow.Window.IsCloseRequested)
            return _mainWindow.Window;

        _gameLoop = Services.GetRequiredService<GameLoop>();
        _gameLoop.Start();
        
        OnLaunched();
        
        return _mainWindow.Window;
    }

    private void Iterate()
    {
        _mainWindow!.SynchronizeWindowState();
        _gameLoop!.Tick(_shutdownSource.Token);
        
        if (_shutdownSource.IsCancellationRequested) return;
        
        _mainWindow.DrawFrame();
    }

    private void Stop()
    {
        using var window = _mainWindow;
        _mainWindow = null;
        try
        {
            if (_gameLoop is not null)
                OnShuttingDown();
        }
        finally
        {
            _gameLoop?.Stop();
            
            if (_hostStarted)
                Host.StopAsync().GetAwaiter().GetResult();
        }
    }
}

public partial class GameApplication
{
    /// <summary>
    /// Called after the window and game loop are ready, before the first update.
    /// </summary>
    protected virtual void OnLaunched() { }

    /// <summary>
    /// Called before the host stops, while the window and its graphics resources are still available.
    /// </summary>
    protected virtual void OnShuttingDown() { }
}
