using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Sdl;

namespace Beehive.Framework.Hosting;

public class GameApplication : IDisposable
{
    private readonly CancellationTokenSource _shutdownSource = new();
    
    private bool _runRequested = false;
    private bool _launched = false;
    
    public IHost Host { get; internal set; } = null!;

    public IServiceProvider Services => Host.Services;
    
    public void Run()
    {
        if (_runRequested) throw new InvalidOperationException("Game application already launched.");
        _runRequested = true;

        var hostAppLifetime = Services.GetRequiredService<IHostApplicationLifetime>();
        using var stoppingRegistration = hostAppLifetime.ApplicationStopping.Register(Shutdown);
        
        SdlWindowing.Use();
        
        IWindowSurface windowSurface = Services.GetRequiredService<IWindowSurface>();
        IWindow nativeWindow = windowSurface.NativeWindow;
        nativeWindow.Closing += Shutdown;
        
        var renderer = Services.GetRequiredService<IRenderer>();
        var gameLoop = Services.GetRequiredService<GameLoop>();
        
        try
        {
            Host.StartAsync().GetAwaiter().GetResult();
            
            GameWindow? userWindow = Services.GetService<GameWindow>();
            userWindow?.InitializeNativeWindow(nativeWindow);
            
            nativeWindow.Initialize();
            renderer.Initialize();
            
            if (_shutdownSource.IsCancellationRequested) return;
            _launched = true;
            OnLaunched();
            if (_shutdownSource.IsCancellationRequested) return;
            
            gameLoop.Start();
            nativeWindow.Run(() => gameLoop.Tick(_shutdownSource.Token));
            nativeWindow.DoEvents();
        }
        finally
        {
            // We have agreed that
            // overrides of `GameApplication.OnLaunched`,
            // as well as the `StopAsync` methods for the various services within the `Host`,
            // should NOT throw exceptions.
            
            gameLoop.Stop();
            nativeWindow.Closing -= Shutdown;
            if (_launched) OnShuttingDown();
            
            Host.StopAsync().GetAwaiter().GetResult();
        }
    }

    public void Shutdown() => _shutdownSource.Cancel();

    public void Dispose()
    {
        try
        {
            // The host will release registered services in reverse order.
            Host.Dispose();
        }
        finally
        {
            _shutdownSource.Dispose();
        }
    }
    
    protected virtual void OnLaunched() { }
    
    protected virtual void OnShuttingDown() { }
}
