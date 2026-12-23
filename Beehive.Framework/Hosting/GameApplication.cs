using Beehive.Framework.Helpers;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SDL3;

namespace Beehive.Framework.Hosting;

public partial class GameApplication
{
    // Set by GameApplicationBuilder during build; for internal framework use
    internal ServiceProvider _internalServices = null!;
    
    // Use the volatile keyword to keep multithreaded reads/writes safe while keeping overhead low
    private volatile int _requestShutdown = 0;
    private ILogger<GameApplication>? _logger;
    
    public void Run()
    {
        using (_internalServices)
        {
            _logger = _internalServices.GetService<ILogger<GameApplication>>();
            GameLoop loop = _internalServices.GetRequiredService<GameLoop>();
            
            InternalLaunch(loop, out var window, out var surface, out var pipeline);
            RunMainLoop(loop, window, surface, pipeline);
            InternalShutdown(loop, window, surface, pipeline);
        }
        
        LogExited();
    }

    /// <summary>
    /// Requests shutdown of the application. This method is guaranteed to be thread-safe.
    /// </summary>
    public void Shutdown()
    {
        // The volatile keyword guarantees this write is safe
        _requestShutdown = 1;
    }

    private void RunMainLoop(GameLoop gameLoop, NativeWindow nativeWindow, IWindowSurface surface, IRenderPipeline? pipeline)
    {
        // Our framework currently targets desktop platforms,
        // so we chose to stick with the traditional loop approach here
        // rather than SDL3's main-callback mode
        // ( SDL3's main-callback mode is in fact still implemented as a loop on desktop platforms ),
        // which reduces P/Invoke calls on one hand
        // and simplifies lifecycle management on the other.

        while (_requestShutdown == 0)
        {
            gameLoop.BeginTick();

            while (SDL.PollEvent(out var sdlEvent))
            {
                SDL.EventType eventType = (SDL.EventType)sdlEvent.Type;

                switch (eventType)
                {
                    case SDL.EventType.Quit:
                        Shutdown();
                        break;
                    
                    // Note that the framework currently only supports a single main window
                    case SDL.EventType.WindowPixelSizeChanged when
                        sdlEvent.Window.WindowID == nativeWindow.WindowId:
                    {
                        uint width = (uint)sdlEvent.Window.Data1;
                        uint height = (uint)sdlEvent.Window.Data2;
                        
                        surface.Resize(width, height);
                        pipeline?.Resize(width, height);
                    }
                        break;
                }
            }
            
            // Run the game loop and update the game tick
            GameUpdateTime updateTime = gameLoop.Tick();

            // If the window is minimized, skip rendering and presenting this frame
            if (!nativeWindow.IsMinimized)
            {
                pipeline?.Execute();
                surface.Present();
            }
            else
            {
                // When not rendering, wait out the rest of the current budget
                // to avoid busy-spinning and pegging the CPU while the window is minimized
                gameLoop.WaitForNextTick();
            }
        }
    }

    private void InternalLaunch(GameLoop gameLoop, out NativeWindow window, out IWindowSurface surface, out IRenderPipeline? pipeline)
    {
        // Initialize the SDL video subsystem
        SdlHelper.ThrowIfFailed(SDL.Init(SDL.InitFlags.Video));

        WindowOptions options = _internalServices
            .GetRequiredService<IOptions<GameApplicationOptions>>()
            .Value.GameWindowOptions;
        
        (IWindowFactory windowFactory, IRenderPipelineProvider? pipelineProvider) = _internalServices
            .GetRequiredService<BackendProviderResolver>()
            .Resolve();

        window = windowFactory.CreateWindow(options);
        surface = windowFactory.CreateSurface(window.Handle);
        
        // Initialize the user's window type (if any)
        _internalServices
            .GetService<GameWindow>()?
            .Initialize(window, surface);
        
        // Initialize the user's render pipeline (if any)
        pipeline = pipelineProvider?.CreateRenderPipeline(surface);
        pipeline?.Initialize();

        LogInternalLaunched();
        OnLaunched();
        
        // Start timing only after OnLaunched, so user code doesn't slow down the game's very first moment
        gameLoop.Start();
    }
    
    private void InternalShutdown(GameLoop gameLoop, NativeWindow window, IWindowSurface surface, IRenderPipeline? pipeline)
    {
        // Stop the game loop first, then clean up resources
        gameLoop.Stop();
        
        LogInternalShuttingdown();
        OnShuttingDown();
        
        pipeline?.Dispose();
        surface.Dispose();
        window.Destroy();
        
        SDL.Quit();
    }
}

public partial class GameApplication
{
    protected virtual void OnLaunched() { }

    protected virtual void OnShuttingDown() { }
}

public partial class GameApplication
{
    [LoggerMessage(Level = LogLevel.Information, Message = "GameApplication Launched.")]
    private partial void LogInternalLaunched();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "GameApplication Shutting down.")]
    private partial void LogInternalShuttingdown();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "GameApplication Exited.")]
    private partial void LogExited();
}
