using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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

        var coreWindow = Services.GetRequiredService<GameWindow>().CoreWindow;
        var renderer = Services.GetRequiredService<IRenderer>();
        var graphicsSurface = Services.GetRequiredService<IGraphicsSurface>();
        var gameLoop = Services.GetRequiredService<GameLoop>();
        var hostAppLifetime = Services.GetRequiredService<IHostApplicationLifetime>();
        
        try
        {
            Host.StartAsync().GetAwaiter().GetResult();
            using var stoppingRegistration = hostAppLifetime.ApplicationStopping.Register(Shutdown);
            coreWindow.Closing += Shutdown;
            coreWindow.Initialize();
            graphicsSurface.Initialize(coreWindow);
            renderer.Initialize(coreWindow);
            
            if (_shutdownSource.IsCancellationRequested) return;
            _launched = true;
            OnLaunched();
            if (_shutdownSource.IsCancellationRequested) return;
            
            gameLoop.Start();
            coreWindow.Run(() => gameLoop.Tick(coreWindow, _shutdownSource.Token));
            coreWindow.DoEvents();
        }
        finally
        {
            // We have agreed that
            // overrides of `GameApplication.OnLaunched`,
            // as well as the `StopAsync` methods for the various services within the `Host`,
            // should NOT throw exceptions.
            
            gameLoop.Stop();
            coreWindow.Closing -= Shutdown;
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
