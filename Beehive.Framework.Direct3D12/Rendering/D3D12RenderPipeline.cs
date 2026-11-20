using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Descriptor;
using Beehive.Framework.Direct3D12.Helpers;
using Beehive.Framework.Direct3D12.Rendering.Buffers;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Silk.NET.Direct3D12;
using Silk.NET.Maths;

// ReSharper disable FieldCanBeMadeReadOnly.Global
// ReSharper disable MemberCanBePrivate.Global
// ReSharper disable InconsistentNaming

namespace Beehive.Framework.Direct3D12.Rendering;

public unsafe partial class D3D12RenderPipeline(
    IGraphicsSurface graphicsSurface,
    IRenderer renderer,
    D3D12GraphicsDevice graphicsDevice) : IRenderPipeline
{
    protected readonly D3D12GraphicsDevice _graphicsDevice = graphicsDevice;
    protected readonly D3D12GraphicsSurface _graphicsSurface = (D3D12GraphicsSurface)graphicsSurface;
    protected readonly D3D12Renderer _renderer = (D3D12Renderer)renderer;

    protected DXGISwapChain _swapChain = null!;
    protected D3D12DescriptorHeapSet _heapSet = null!;
    protected D3D12RenderPassContext _context = null!;
    protected D3D12StagingBufferPool _stagingBufferPool = null!;

    protected ID3D12Device10* _device;

    protected uint _frameCount;
    protected ulong _fenceValue;

    protected D3D12ResourceDescriptor[] _swapChainDescriptors = [];
    private ResourceBarrier[][] _swapChainBarriers = [];
    
    protected Box2D<int> _scissor = new(new Vector2D<int>(0, 0), new Vector2D<int>(0, 0));
    protected Viewport _viewport = new()
    {
        TopLeftX = 0,
        TopLeftY = 0,
        Width = 0,
        Height = 0,
        MinDepth = 0f,
        MaxDepth = 1f
    };
    
    private bool _disposed;
    
    public void Initialize()
    {
        _swapChain = _graphicsSurface.SwapChain;
        _context = new D3D12RenderPassContext(
            _graphicsDevice,
            _renderer.DirectCommandQueue,
            _swapChain.GetFrameCount()
        );

        _device = _graphicsDevice.GetDevice();
        _frameCount = _swapChain.GetFrameCount();
        _stagingBufferPool = new D3D12StagingBufferPool((ID3D12Device*)_device, _renderer.DirectCommandQueue);

        var windowSize = _swapChain.GetFrameSize();
        _scissor.Max.X = unchecked((int)windowSize.X);
        _scissor.Max.Y = unchecked((int)windowSize.Y);
        _viewport.Width = windowSize.X;
        _viewport.Height = windowSize.Y;

        InitializeResources();
        InitializeSwapChainResources();
        InitializePasses();
    }

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        UpdatePasses(in gameUpdateTime);
    }

    public void Execute()
    {
        uint frameIndex = _swapChain.GetCurrentFrameIndex();
        
        _context.BeginCommand(frameIndex, out var cmd);
        {
            UploadResources(cmd, frameIndex);

            cmd->RSSetScissorRects(1, ref _scissor);
            cmd->RSSetViewports(1, ref _viewport);
        
            fixed (ResourceBarrier* barrierPtr = _swapChainBarriers[frameIndex])
            {
                cmd->ResourceBarrier(1, in barrierPtr[0]);
                ExecutePasses(cmd, _swapChainDescriptors[frameIndex].CpuHandle);
                cmd->ResourceBarrier(1, in barrierPtr[1]);
            }
        }
        _context.EndCommand();
        _fenceValue = _context.ExecuteCommand();
        _stagingBufferPool.Commit(_fenceValue);
    }
    
    public void Resize(uint width, uint height)
    {
        _scissor.Max.X = unchecked((int)width);
        _scissor.Max.Y = unchecked((int)height);
        _viewport.Width = width;
        _viewport.Height = height;
        
        ResizeSwapChainResources();
        ResizeResources(width, height);
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        DisposePasses();
        DisposeResources();
        
        _heapSet.Dispose();
        _stagingBufferPool.Dispose();
        _context.Dispose();
    }
}

public unsafe partial class D3D12RenderPipeline
{
    private void InitializeSwapChainResources()
    {
        _swapChainDescriptors = new D3D12ResourceDescriptor[_frameCount];
        _swapChainBarriers = new ResourceBarrier[_frameCount][];
        for (uint i = 0; i < _frameCount; i++)
        {
            var swapChainBuffer = _swapChain.GetBuffer(i);
            var swapChainBufferPtr = swapChainBuffer.GetResource();
            _heapSet[DescriptorHeapType.Rtv].Allocate(out var cpuHandle, out _);
            _device->CreateRenderTargetView(swapChainBufferPtr, null, cpuHandle);
            _swapChainDescriptors[i] = new D3D12ResourceDescriptor(swapChainBuffer, cpuHandle, null, DescriptorHeapType.Rtv);
            _swapChainBarriers[i] =
            [
                D3D12ResourceBarrier.Transition(swapChainBufferPtr, ResourceStates.Present, ResourceStates.RenderTarget),
                D3D12ResourceBarrier.Transition(swapChainBufferPtr, ResourceStates.RenderTarget, ResourceStates.Present)
            ];
        }
    }
    
    private void ResizeSwapChainResources()
    {
        for (int i = 0; i < _swapChainDescriptors.Length; i++)
        {
            var (resource, cpuHandle, _, _) =  _swapChainDescriptors[i];
            var resourcePtr = resource.GetResource();
            _device->CreateRenderTargetView(resourcePtr, null, cpuHandle);
            _swapChainBarriers[i] =
            [
                D3D12ResourceBarrier.Transition(resourcePtr, ResourceStates.Present, ResourceStates.RenderTarget),
                D3D12ResourceBarrier.Transition(resourcePtr, ResourceStates.RenderTarget, ResourceStates.Present)
            ];
        }
    }
}

public unsafe partial class D3D12RenderPipeline
{
    protected virtual void InitializeResources() { }
    
    protected virtual void UploadResources(ID3D12GraphicsCommandList5* commandList, uint frameIndex) { }
    
    protected virtual void ResizeResources(uint width, uint height) { }
    
    protected virtual void DisposeResources() { }
}

public unsafe partial class D3D12RenderPipeline
{
    protected virtual void InitializePasses() {}
    
    protected virtual void UpdatePasses(in GameUpdateTime gameUpdateTime) { }
    
    protected virtual void ResizePasses(uint width, uint height) { }

    protected virtual void ExecutePasses(ID3D12GraphicsCommandList5* commandList, /*uint frameIndex, */CpuDescriptorHandle backBufferHandle) { }
    
    protected virtual void DisposePasses() { }
}
