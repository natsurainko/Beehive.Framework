using Beehive.Framework.Direct3D12.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Silk.NET.DXGI;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed class D3D12GraphicsSurface(D3D12Renderer renderer, D3D12GraphicsDevice graphicsDevice, GameApplicationOptions applicationOptions) : IGraphicsSurface
{
    public DXGISwapChain SwapChain { get; private set; } = null!;

    public bool VSync { get => SwapChain?.EnableVSync ?? false; set =>  SwapChain?.EnableVSync = value; }

    public Vector2D<uint> FrameSize { get; private set; }

    public void Initialize(IWindow window)
    {
        SwapChain = graphicsDevice.CreateSwapChain
        (
            renderer.DirectCommandQueue,
            window,
            new SwapChainDesc1
            {
                Format = Format.FormatB8G8R8A8Unorm,
                Stereo = false,
                SampleDesc = new SampleDesc(1, 0),
                Scaling = Scaling.None,
                BufferUsage = DXGI.UsageRenderTargetOutput,
                BufferCount = 2,
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Unspecified,
                Flags = (uint)SwapChainFlag.AllowTearing
            }
        );
        
        window.FramebufferResize += size =>
        {
            uint width = (uint)size.X;
            uint height = (uint)size.Y;
            FrameSize = new Vector2D<uint>(width, height);
            SwapChain.Resize(width, height);
            renderer.RenderPipeline?.Resize(width, height);
        };
        
        VSync = applicationOptions.GraphicsSurfaceOptions.VSync;
        FrameSize = new Vector2D<uint>((uint)window.Size.X, (uint)window.Size.Y);
        
        SwapChain.WaitForFrameLatency();
        SwapChain.WaitForFrameFence();
    }

    public void Present()
    {
        SwapChain.Present();
        SwapChain.WaitForFrameLatency();
        SwapChain.WaitForFrameFence();
    }

    public void Dispose()
    {
        SwapChain.WaitForFrameFence();
        SwapChain.Dispose();
    }
}
