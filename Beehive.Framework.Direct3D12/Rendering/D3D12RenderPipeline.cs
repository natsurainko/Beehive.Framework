using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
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

    protected ID3D12Device10* _device;
    protected ID3D12GraphicsCommandList5* _cmd;
    protected ID3D12DescriptorHeap*[] _heaps = new ID3D12DescriptorHeap*[2];
    
    protected D3D12CommandQueue _directQueue = null!;
    protected D3D12CommandList _commandList = null!;
    protected DXGISwapChain _swapChain = null!;
    protected FrameContext[] _frameContexts = null!;
    
    protected D3D12DescriptorHeapSet _heapSet = null!;
    protected D3D12StagingBufferPool _stagingBufferPool = null!;

    protected ulong _fenceValue;
    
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
        _directQueue = _renderer.DirectCommandQueue;
        _commandList = _graphicsDevice.CreateCommandList(CommandListType.Direct);
        
        _device = _graphicsDevice.GetDevice();
        _cmd = _commandList.GetD3D12GraphicsCommandList();
        
        var windowSize = _swapChain.GetFrameSize();
        _scissor.Max.X = unchecked((int)windowSize.X);
        _scissor.Max.Y = unchecked((int)windowSize.Y);
        _viewport.Width = windowSize.X;
        _viewport.Height = windowSize.Y;
        
        _frameContexts = new FrameContext[_swapChain.GetFrameCount()];
        for (uint i = 0; i < _frameContexts.Length; i++)
        {
            ref FrameContext ctx = ref _frameContexts[i];
            ctx.FrameIndex = i;
            ctx.CommandAllocator = _graphicsDevice.CreateCommandAllocator(CommandListType.Direct);
        }
        
        _stagingBufferPool = new D3D12StagingBufferPool((ID3D12Device*)_device, _directQueue);
        
        using var allocator = _graphicsDevice.CreateCommandAllocator(CommandListType.Direct);
        using var commands = _graphicsDevice.CreateCommandList(CommandListType.Direct);
        commands.BeginCommand(allocator);
        {
            D3D12GraphicsResourceFactory resourceFactory = new (_device, commands, _stagingBufferPool);
            InitializeResources();
            InitializeSwapChainResources();
            InitializePasses(resourceFactory);

            _heaps[0] = _heapSet[DescriptorHeapType.CbvSrvUav].GetDescriptorHeap();
            _heaps[1] = _heapSet[DescriptorHeapType.Sampler].GetDescriptorHeap();
        }
        commands.EndCommand();

        ulong fenceValue = _directQueue.ExecuteCommandList(commands);
        _stagingBufferPool.Commit(fenceValue);
        _directQueue.WaitForFence(fenceValue);
    }

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        UpdatePasses(in gameUpdateTime);
    }

    public void Execute()
    {
        ref var ctx = ref _frameContexts[_swapChain.GetCurrentFrameIndex()];
        
        _commandList.BeginCommand(ctx.CommandAllocator);
        {
            UploadResources(ref ctx);

            _cmd->RSSetScissorRects(1, ref _scissor);
            _cmd->RSSetViewports(1, ref _viewport);

            fixed (ID3D12DescriptorHeap** heapPtr = _heaps)
                _cmd->SetDescriptorHeaps(2, heapPtr);
        
            fixed (ResourceBarrier* barrierPtr = ctx.BackBufferBarriers)
            {
                _cmd->ResourceBarrier(1, in barrierPtr[0]);
                ExecutePasses(ref ctx);
                _cmd->ResourceBarrier(1, in barrierPtr[1]);
            }
        }
        _commandList.EndCommand();
        _fenceValue = _directQueue.ExecuteCommandList((ID3D12CommandList*)_cmd);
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
        ResizePasses(width, height);
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        DisposePasses();
        DisposeResources();
        
        _heapSet.Dispose();
        _stagingBufferPool.Dispose();

        for (int i = 0; i < _frameContexts.Length; i++)
        {
            ref FrameContext ctx = ref _frameContexts[i];
            ctx.CommandAllocator.Dispose();
        }
        
        _commandList.Dispose();
    }
}

public unsafe partial class D3D12RenderPipeline
{
    private void InitializeSwapChainResources()
    {
        for (uint i = 0; i < _frameContexts.Length; i++)
        {
            var swapChainBuffer = _swapChain.GetBuffer(i);
            var swapChainBufferPtr = swapChainBuffer.GetResource();
            
            _heapSet[DescriptorHeapType.Rtv].Allocate(out var cpuHandle, out _);
            _device->CreateRenderTargetView(swapChainBufferPtr, null, cpuHandle);
            
            ref FrameContext ctx = ref _frameContexts[i];
            ctx.BackBufferResource = swapChainBuffer;
            ctx.BackBufferHandle = cpuHandle;
            ctx.BackBufferBarriers = 
            [
                D3D12ResourceBarrier.Transition(swapChainBufferPtr, ResourceStates.Present, ResourceStates.RenderTarget),
                D3D12ResourceBarrier.Transition(swapChainBufferPtr, ResourceStates.RenderTarget, ResourceStates.Present)
            ];
        }
    }
    
    private void ResizeSwapChainResources()
    {
        for (uint i = 0; i < _frameContexts.Length; i++)
        {
            ref FrameContext ctx = ref _frameContexts[i];
            var swapChainBufferPtr = ctx.BackBufferResource.GetResource();
            
            _device->CreateRenderTargetView(swapChainBufferPtr, null, ctx.BackBufferHandle);
            ctx.BackBufferBarriers =
            [
                D3D12ResourceBarrier.Transition(swapChainBufferPtr, ResourceStates.Present, ResourceStates.RenderTarget),
                D3D12ResourceBarrier.Transition(swapChainBufferPtr, ResourceStates.RenderTarget, ResourceStates.Present)
            ];
        }
    }
}

public unsafe partial class D3D12RenderPipeline
{
    protected virtual void InitializeResources() { }
    
    protected virtual void UploadResources(ref readonly FrameContext frameContext) { }
    
    protected virtual void ResizeResources(uint width, uint height) { }
    
    protected virtual void DisposeResources() { }
}

public unsafe partial class D3D12RenderPipeline
{
    protected virtual void InitializePasses(D3D12GraphicsResourceFactory resourceFactory) {}
    
    protected virtual void UpdatePasses(in GameUpdateTime gameUpdateTime) { }
    
    protected virtual void ResizePasses(uint width, uint height) { }

    protected virtual void ExecutePasses(ref readonly FrameContext frameContext) { }
    
    protected virtual void DisposePasses() { }
}

public unsafe partial class D3D12RenderPipeline
{
    protected struct FrameContext
    {
        public uint FrameIndex;
        
        public CpuDescriptorHandle BackBufferHandle;
        public ResourceBarrier[] BackBufferBarriers;
        public DXGISwapChainBuffer BackBufferResource;

        public D3D12CommandAllocator CommandAllocator;
    }
}
