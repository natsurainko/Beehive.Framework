using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Windowing;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Windowing;

public sealed class D3D12WindowSurface : IWindowSurface
{
    public DXGISwapChain SwapChain { get; }

    public Vector2D<uint> FrameSize => SwapChain.GetFrameSize();

    public bool VSync
    {
        get => SwapChain.VSync;
        set => SwapChain.VSync = value;
    }

    internal D3D12WindowSurface(D3D12GraphicsDevice device, nint hwnd, Vector2D<uint> frameSize, bool vsync)
    {
        SwapChain = device.CreateSwapChain
        (
            device.DefaultCommandQueues[CommandListType.Direct],
            hwnd,
            new SwapChainDesc1
            {
                Width = frameSize.X,
                Height = frameSize.Y,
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

        try
        {
            VSync = vsync;
            SwapChain.WaitForFrameLatency();
            SwapChain.WaitForFrameFence();
        }
        catch
        {
            SwapChain.Dispose();
            throw;
        }
    }

    public void Resize(Vector2D<uint> frameSize) => SwapChain.Resize(frameSize.X, frameSize.Y);

    public void Present()
    {
        SwapChain.Present();
        SwapChain.WaitForFrameLatency();
        SwapChain.WaitForFrameFence();
    }

    public void Dispose() => SwapChain.Dispose();
}
