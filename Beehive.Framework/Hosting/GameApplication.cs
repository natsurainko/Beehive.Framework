using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SDL3;

namespace Beehive.Framework.Hosting;

public partial class GameApplication
{
    private readonly CancellationTokenSource _shutdownSource = new();

    private GameLoop _gameLoop = null!;
    private NativeWindow? _mainWindow;

    public IHost Host { get; internal set; } = null!;

    public IServiceProvider Services => Host.Services;

    public void Run(string[]? args = null)
    {
        _instance = this;
        SDL.RunMainCallbacks<GameApplication>(args);
    }

    public void Shutdown() => _shutdownSource.Cancel();

    private void Launch()
    {
        ThrowIfFailed(SDL.Init(SDL.InitFlags.Video), "SDL_Init");

        Host.StartAsync().GetAwaiter().GetResult();

        var hostAppLifetime = Services.GetRequiredService<IHostApplicationLifetime>();
        _ = hostAppLifetime.ApplicationStopping.Register(Shutdown);
        
        WindowSurfaceOptions surfaceOptions = Services.GetRequiredService<IOptions<WindowSurfaceOptions>>().Value;
        IGraphicsBackendProvider backendProvider = Services
            .GetRequiredService<BackendProviderResolver>()
            .GetBackendProvider();

        _mainWindow = CreateMainWindow(surfaceOptions.NativeWindowOptions, backendProvider);
        Services.GetService<GameWindow>()?.Initialize(_mainWindow);

        _gameLoop = Services.GetRequiredService<GameLoop>();
        _gameLoop.Start();

        OnLaunched();
    }

    private static NativeWindow CreateMainWindow(WindowOptions options, IGraphicsBackendProvider backendProvider)
    {
        backendProvider.ConfigureNativeWindow(ref options.WindowFlags);

        IntPtr handle = SDL.CreateWindow(options.Title, options.Size.X, options.Size.Y, options.WindowFlags);
        if (handle == IntPtr.Zero)
            throw new InvalidOperationException($"SDL_CreateWindow failed: {SDL.GetError()}");

        NativeWindow window = new(handle);
        IWindowSurface surface = backendProvider.CreateWindowSurface(window);
        window.AttachSurface(surface);
        
        return window;
    }

    private static void ThrowIfFailed(bool result, string operation)
    {
        if (!result)
            throw new InvalidOperationException($"{operation} failed: {SDL.GetError()}");
    }

    protected virtual void OnLaunched() { }

    protected virtual void OnShuttingDown() { }
}

public partial class GameApplication : SDL.IMainCallbacks<GameApplication>
{
    private static GameApplication? _instance;

    public static SDL.AppResult AppInit(out GameApplication? app, string[] args)
    {
        if (_instance == null)
        {
            app = null;
            return SDL.AppResult.Failure;
        }

        app = _instance;
        app.Launch();

        return app._shutdownSource.IsCancellationRequested
            ? SDL.AppResult.Success
            : SDL.AppResult.Continue;
    }

    public SDL.AppResult AppIterate()
    {
        if (_shutdownSource.IsCancellationRequested)
            return SDL.AppResult.Success;

        _gameLoop.Tick(_shutdownSource.Token);

        if (_shutdownSource.IsCancellationRequested)
            return SDL.AppResult.Success;

        if (_mainWindow is { IsHidden: false, IsMinimized: false })
            _mainWindow.Surface!.Render();
        
        _mainWindow!.Surface!.Present();

        return SDL.AppResult.Continue;
    }

    public SDL.AppResult AppEvent(ref SDL.Event @event)
    {
        if ((SDL.EventType)@event.Type == SDL.EventType.Quit)
            return SDL.AppResult.Success;

        if (@event.Type is >= (uint)SDL.EventType.WindowFirst and <= (uint)SDL.EventType.WindowLast &&
            _mainWindow is not null &&
            @event.Window.WindowID == _mainWindow.WindowId)
        {
            _mainWindow.DoEvent(@event);
        }

        return SDL.AppResult.Continue;
    }

    public void AppQuit(SDL.AppResult result)
    {
        try
        {
            _mainWindow?.Dispose();
            _mainWindow = null;
        }
        finally
        {
            SDL.Quit();

            Host.StopAsync().GetAwaiter().GetResult();
            Host.Dispose();
            _shutdownSource.Dispose();

            OnShuttingDown();
        }
    }
}
