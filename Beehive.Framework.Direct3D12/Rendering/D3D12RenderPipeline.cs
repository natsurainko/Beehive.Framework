using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Descriptor;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Rendering;

public unsafe partial class D3D12RenderPipeline(
    IGraphicsSurface graphicsSurface,
    IRenderer renderer,
    D3D12GraphicsDevice graphicsDevice) : IRenderPipeline
{
    protected readonly D3D12GraphicsSurface _graphicsSurface = (D3D12GraphicsSurface)graphicsSurface;
    protected readonly D3D12Renderer _renderer = (D3D12Renderer)renderer;

    protected DXGISwapChain _swapChain = null!;
    protected D3D12DescriptorHeapSet _heapSet = null!;
    protected D3D12RenderPassContext _context = null!;

    protected ID3D12Device10* _device;
    protected ID3D12CommandQueue* _commandQueue;

    protected uint _frameCount;

    protected D3D12ResourceDescriptor[] _swapChainDescriptors = [];

    private bool _disposed;
    
    public void Initialize()
    {
        _swapChain = _graphicsSurface.SwapChain;
        _context = new D3D12RenderPassContext(graphicsDevice, _swapChain.GetFrameCount());

        _device = graphicsDevice.GetDevice();
        _commandQueue = _renderer.DirectCommandQueue.GetD3D12CommandQueue();
        _frameCount = _swapChain.GetFrameCount();

        InitializeResources();
        _heapSet = InitializeHeapSet();
        InitializeSwapChainViews();
        InitializeDescriptors();
        InitializeBarriers();
    }

    protected virtual D3D12DescriptorHeapSet InitializeHeapSet() => new((ID3D12Device*)_device, rtvCount: _frameCount);

    protected virtual void InitializeResources() { }

    protected virtual void InitializeDescriptors() { }

    protected virtual void InitializeBarriers() { }

    protected virtual void DisposeBarriers() { }

    private void InitializeSwapChainViews()
    {
        _swapChainDescriptors = new D3D12ResourceDescriptor[_frameCount];
        for (uint i = 0; i < _frameCount; i++)
        {
            var swapChainBuffer = _swapChain.GetBuffer(i);
            _heapSet[DescriptorHeapType.Rtv].Allocate(out var cpuHandle, out _);
            _device->CreateRenderTargetView(swapChainBuffer.GetResource(), null, cpuHandle);
            _swapChainDescriptors[i] = new D3D12ResourceDescriptor(swapChainBuffer, cpuHandle, null, DescriptorHeapType.Rtv);
        }
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            DisposeBarriers();
            DisposeResources();
        }
        finally
        {
            _context.Dispose();
            _heapSet.Dispose();
        }
    }
    
    protected virtual void DisposeResources() { }
}

public unsafe partial class D3D12RenderPipeline
{
    public virtual void Update(in GameUpdateTime gameUpdateTime) { }

    public void Execute()
    {
        uint frameIndex = _swapChain.GetCurrentFrameIndex();
        _context.BeginCommand(frameIndex, out var cmd);
        ExecutePasses(cmd);
        _context.EndCommand();
        _commandQueue->ExecuteCommandLists(1, (ID3D12CommandList**)&cmd);
    }

    protected virtual void UploadResources(ID3D12GraphicsCommandList5* commandList, uint frameIndex) { }

    protected virtual void ExecutePasses(ID3D12GraphicsCommandList5* commandList) { }
}

public unsafe partial class D3D12RenderPipeline
{
    public void Resize(uint width, uint height)
    {
        ResizeSwapChainViews();
        ResizeResources(width, height);
        ResizeDescriptors(width, height);
        ResizeBarriers(width, height);
    }

    protected virtual void ResizeResources(uint width, uint height) { }

    protected virtual void ResizeDescriptors(uint width, uint height) { }

    protected virtual void ResizeBarriers(uint width, uint height) { }

    private void ResizeSwapChainViews()
    {
        foreach (var (resource, cpuHandle, _, _) in _swapChainDescriptors)
            _device->CreateRenderTargetView(resource.GetResource(), null, cpuHandle);
    }
}
