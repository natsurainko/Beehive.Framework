using SDL3;

namespace Beehive.Framework.Windowing.Sdl;

internal sealed class SdlApplicationRunner(
    Func<NativeWindow?> launch,
    Action iterate,
    Action stop,
    CancellationToken shutdown) : SDL.IMainCallbacks<SdlApplicationRunner>
{
    // SDL's static AppInit callback has no user data parameter, so it needs a way to find the active runner.
    private static SdlApplicationRunner? _current;
    private NativeWindow? _window;
    private int _pixelSizeChanged = 1;

    private bool ShouldExit => shutdown.IsCancellationRequested || _window is not { IsCloseRequested: false };
    
    internal void Run(string[]? args)
    {
        if (Interlocked.CompareExchange(ref _current, this, null) is not null)
            throw new InvalidOperationException("An SDL application is already running.");

        try
        {
            if (SDL.RunMainCallbacks<SdlApplicationRunner>(args) != 0)
                throw new InvalidOperationException($"SDL application failed: {SDL.GetError()}");
        }
        finally
        {
            _current = null;
        }
    }

    public static SDL.AppResult AppInit(out SdlApplicationRunner? app, string[] args)
    {
        app = _current;
        return app?.Initialize() ?? SDL.AppResult.Failure;
    }

    private SDL.AppResult Initialize()
    {
        try
        {
            SdlHelper.ThrowIfFailed(SDL.Init(SDL.InitFlags.Video));
            _window = launch();
            return ShouldExit ? SDL.AppResult.Success : SDL.AppResult.Continue;
        }
        catch
        {
            // If AppInit throws, SDL3-CS has no managed instance on which to call AppQuit.
            stop();
            throw;
        }
    }

    public SDL.AppResult AppIterate()
    {
        if (ShouldExit) return SDL.AppResult.Success;

        if (Interlocked.Exchange(ref _pixelSizeChanged, 0) != 0)
            _window!.RefreshFrameBufferSize();

        iterate();
        
        if (ShouldExit) return SDL.AppResult.Success;
        if (!_window!.CanDraw) SDL.Delay(16); // Avoid busy-waiting when presentation no longer throttles the loop.
        
        return SDL.AppResult.Continue;
    }

    public SDL.AppResult AppEvent(ref SDL.Event @event)
    {
        var type = (SDL.EventType)@event.Type;
        if (type == SDL.EventType.Quit) return SDL.AppResult.Success;

        // Events can arrive on other threads. Defer pixel size queries and resource resizing to the main thread.
        if (type is SDL.EventType.WindowCloseRequested or SDL.EventType.WindowPixelSizeChanged &&
            _window is { } window && @event.Window.WindowID == window.WindowId)
        {
            if (type == SDL.EventType.WindowCloseRequested)
                window.Close();
            else
                Interlocked.Exchange(ref _pixelSizeChanged, 1);
        }
        return SDL.AppResult.Continue;
    }

    // SDL calls SDL_Quit after AppQuit returns.
    public void AppQuit(SDL.AppResult result) => stop();
}
