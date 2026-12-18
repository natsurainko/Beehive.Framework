using System.Runtime.CompilerServices;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SDL3;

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

        SDL.Init(SDL.InitFlags.Video);
        
        IWindowSurface windowSurface = Services.GetRequiredService<IWindowSurface>();
        NativeWindow nativeWindow = windowSurface.NativeWindow;
        
        var renderer = Services.GetRequiredService<IRenderer>();
        var gameLoop = Services.GetRequiredService<GameLoop>();
        
        try
        {
            Host.StartAsync().GetAwaiter().GetResult();
            
            GameWindow? userWindow = Services.GetService<GameWindow>();
            userWindow?.Initialize(nativeWindow);
            renderer.Initialize();
            
            if (_shutdownSource.IsCancellationRequested) return;
            _launched = true;
            OnLaunched();
            if (_shutdownSource.IsCancellationRequested) return;
            
            RunMainLoop(windowSurface, renderer, gameLoop);
        }
        finally
        {
            if (_launched)
                OnShuttingDown();
            
            Host.StopAsync().GetAwaiter().GetResult();
        }
    }

    private void RunMainLoop(IWindowSurface windowSurface, IRenderer renderer, GameLoop gameLoop)
    {
        NativeWindow nativeWindow = windowSurface.NativeWindow;
        SDL.AddEventWatch(WindowExposed, nint.Zero);
        
        gameLoop.Start();
        
        while (!_shutdownSource.IsCancellationRequested)
        {
            while (SDL.PollEvent(out var e))
            {
                switch (e.Type)
                {
                    case (uint)SDL.EventType.Quit:
                        Shutdown();
                        continue;
                    case >= (uint)SDL.EventType.WindowFirst and <= (uint)SDL.EventType.WindowLast when
                        e.Window.WindowID == nativeWindow.WindowId:
                        nativeWindow.DoEvent(e);
                        break;
                }
            }
            
            LoopTick();
        }
        
        gameLoop.Stop();
        return;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void LoopTick()
        {
            gameLoop.Tick(_shutdownSource.Token);
                
            if (nativeWindow is { IsHidden: false, IsMinimized: false })
                renderer.Render();
                
            windowSurface.Present();
        }
        
        bool WindowExposed(nint userdata, ref SDL.Event @event)
        {
            if (@event.Type == (uint)SDL.EventType.WindowExposed) LoopTick();
            return true;
        }
    }

    public void Shutdown() => _shutdownSource.Cancel();

    public void Dispose()
    {
        Host.Dispose();
        _shutdownSource.Dispose();
        SDL.Quit();
    }
    
    protected virtual void OnLaunched() { }
    
    protected virtual void OnShuttingDown() { }
}
