using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Windowing;
using Metal.NET;
using SDL3;
using Silk.NET.Maths;

namespace Beehive.Framework.Metal.Windowing;

public sealed class MetalWindowSurface : IWindowSurface
{
    public const MTLPixelFormat BackBufferFormat = MTLPixelFormat.BGRA8Unorm;
    
    private readonly MetalGraphicsDevice _device;
    private readonly CAMetalLayer _layer;
    private readonly IntPtr _view;
    
    private CAMetalDrawable _drawable;
    private NSAutoreleasePool _framePool;
    private bool _disposed;

    public Vector2D<uint> FrameSize { get; private set; }

    public MTLTexture BackBuffer => !_drawable.IsNull ? _drawable.Texture
        : throw new InvalidOperationException("No Metal drawable is active.");
    
    public bool VSync
    {
        get => _layer.DisplaySyncEnabled;
        set => _layer.DisplaySyncEnabled = value;
    }
    
    public MetalWindowSurface(MetalGraphicsDevice device, IntPtr sdlWindowHandle)
    {
        _device = device;
        _layer = CreateMetalLayer(device, sdlWindowHandle, out _view);
        
        CGSize size = _layer.DrawableSize;
        FrameSize = new Vector2D<uint>((uint)size.Width, (uint)size.Height);
    }

    private static CAMetalLayer CreateMetalLayer(MetalGraphicsDevice device, IntPtr sdlWindowHandle, out IntPtr metalViewPtr)
    {
        // Use an explicit using block to make the NSAutoreleasePool scope clear
        using (NSAutoreleasePool _ = new())
        {
            metalViewPtr = SDL.MetalCreateView(sdlWindowHandle);
            if (metalViewPtr == IntPtr.Zero) throw new InvalidOperationException($"SDL_MetalCreateView: {SDL.GetError()}");

            // The layer is borrowed from the SDL view.
            return new CAMetalLayer(SDL.MetalGetLayer(metalViewPtr))
            {
                Device = device.Device,
                PixelFormat = BackBufferFormat,
                DisplaySyncEnabled = true
            };
        }
    }
    
    internal bool BeginFrame()
    {
        _framePool = new NSAutoreleasePool();
        try
        {
            // Recycle the previous frame slot before asking Core Animation for a scarce drawable.
            _device.WaitForFrameSlot();
            var size = _layer.DrawableSize;
            if (size.Width > 0 && size.Height > 0)
                _drawable = _layer.NextDrawable();
            if (_drawable.IsNull)
            {
                EndFrame();
                return false;
            }
    
            _device.BeginFrame();
            // Silk's context-less FramebufferSize can be in points rather than pixels.
            var texture = _drawable.Texture;
            FrameSize = new((uint)texture.Width, (uint)texture.Height);
            return true;
        }
        catch
        {
            EndFrame();
            throw;
        }
    }

    public void Resize(uint width, uint height)
    {
        // SDL_HINT_VIDEO_METAL_AUTO_RESIZE_DRAWABLE defaults to 1,
        // which takes care of updating metalLayer.drawableSize, so we don't adjust it manually here
        FrameSize = new Vector2D<uint>(width, height);
    }

    public void Present()
    {
        // The game loop calls Present even if Render was skipped while minimized.
        if (_drawable.IsNull) return;
    
        try
        {
            _device.Submit(_drawable);
        }
        finally
        {
            EndFrame();
        }
    }
    
    internal void EndFrame()
    {
        _device.EndFrame();
        _drawable = default;
        if (!_framePool.IsNull) _framePool.Dispose();
        _framePool = default;
    }
    
    public void Dispose()
    {
        if (_disposed) return;
    
        _disposed = true;
        EndFrame();
        
        _device.WaitIdle();
        SDL.MetalDestroyView(_view);
    }
}
