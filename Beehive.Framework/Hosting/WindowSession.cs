using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Beehive.Framework.Windowing.Sdl;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Silk.NET.Maths;

namespace Beehive.Framework.Hosting;

/// <summary>
/// Owns a native window, its presentation surface, and an optional render pipeline.
/// </summary>
/// <remarks>
/// The <see cref="GameWindow"/> borrows the window and surface for the lifetime of this session.
/// </remarks>
internal sealed class WindowSession : IDisposable
{
    private readonly GameWindow? _gameWindow;
    private readonly IWindowSurface _surface;
    private readonly IRenderPipeline? _pipeline;
    private Vector2D<int> _lastPixelSize;
    private bool _disposed;

    internal NativeWindow Window { get; }

    public WindowSession(
        BackendProviderResolver resolver,
        IOptions<GameWindowOptions> options,
        ILogger<WindowSession> logger,
        GameWindow? gameWindow = null)
    {
        var (factory, provider) = resolver.Resolve();
        (Window, _surface) = SdlWindowFactory.Create(options.Value, factory);
        _lastPixelSize = Window.FrameBufferSize;
        _gameWindow = gameWindow;

        try
        {
            logger.LogInformation("Window surface created with {Backend} backend.", factory.Backend);
            // Bind first: the pipeline and its dependencies may access GameWindow in their constructors.
            _gameWindow?.Bind(Window, _surface);
            _pipeline = provider?.CreateRenderPipeline(_surface);
            _pipeline?.Initialize();
            _gameWindow?.NotifyInitialized();
        }
        catch (Exception initializationError)
        {
            try
            {
                Dispose();
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException(initializationError, cleanupError);
            }
            throw;
        }
    }

    /// <summary>
    /// Applies pending size changes to the surface and then the pipeline once the window can draw.
    /// </summary>
    internal void SynchronizeWindowState()
    {
        var pixels = Window.FrameBufferSize;
        if (pixels == _lastPixelSize || !Window.CanDraw) return;

        _surface.Resize(pixels.As<uint>());
        _pipeline?.Resize(_surface.FrameSize.X, _surface.FrameSize.Y);
        
        _lastPixelSize = pixels;
    }

    /// <summary>
    /// Runs the optional pipeline and presents the frame unless the window is closing or cannot draw.
    /// </summary>
    internal void DrawFrame()
    {
        if (Window.IsCloseRequested || !Window.CanDraw) return;

        _pipeline?.Execute();
        _surface.Present();
    }

    /// <summary>
    /// Disposes the pipeline while its surface is still valid, then releases the surface and destroys the window.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _pipeline?.Dispose();
        }
        finally
        {
            _gameWindow?.Unbind();
            
            try
            {
                _surface.Dispose();
            }
            finally
            {
                Window.Destroy();
            }
        }
    }
}
