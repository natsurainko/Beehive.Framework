using Beehive.Framework.Direct3D12.Graphics.Command;
using Microsoft.Win32.SafeHandles;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using Silk.NET.Maths;
using static Beehive.Framework.Direct3D12.Constants;

namespace Beehive.Framework.Direct3D12.Windowing;

public sealed unsafe class DXGISwapChain : IDisposable
{
    private readonly D3D12CommandQueue _commandQueue;
    
    private ComPtr<IDXGISwapChain4> _swapChain;
    
    private readonly DXGISwapChainBuffer[] _buffers;
    private readonly ulong[] _fenceValues;
    private SwapChainDesc1 _swapChainDesc;
    
    private readonly uint _frameCount;
    private uint _frameIndex;

    private readonly EventWaitHandle _frameLatencyEvent;
    
    private uint _presentFlags;
    private uint _presentSyncInterval = 1;

    public bool VSync
    {
        get;
        set
        {
            if (value)
            {
                _presentSyncInterval = 1;
                _presentFlags = 0;
            }
            else
            {
                _presentSyncInterval = 0;
                _presentFlags = DXGI.PresentAllowTearing;
            }

            field = value;
        }
    }

    public DXGISwapChain(D3D12CommandQueue commandQueue, IDXGIFactory7* dxgiFactory, nint windowHandle, in SwapChainDesc1 swapChainDesc)
    {
        _commandQueue = commandQueue;
        _swapChainDesc = swapChainDesc;
        _swapChainDesc.Flags |= (uint)SwapChainFlag.FrameLatencyWaitableObject;

        if (commandQueue.GetCommandQueueDesc().Type != CommandListType.Direct)
            throw new ArgumentException("Presentation requires a Direct command queue.", nameof(commandQueue));
        if (windowHandle == 0)
            throw new ArgumentException("An initialized Win32 HWND is required.", nameof(windowHandle));
        
        using ComPtr<IDXGISwapChain1> baseSwapChain = default;
        fixed (SwapChainDesc1* descPtr = &_swapChainDesc)
        {
            SilkMarshal.ThrowHResult(dxgiFactory->CreateSwapChainForHwnd
            (
                (IUnknown*)commandQueue.GetD3D12CommandQueue(),
                windowHandle,
                descPtr,
                null,
                null,
                baseSwapChain.GetAddressOf()
            ));
        }
        
        _frameCount = _swapChainDesc.BufferCount;
        _buffers = new DXGISwapChainBuffer[_frameCount];
        _fenceValues = new ulong[_frameCount];
        
        SilkMarshal.ThrowHResult(baseSwapChain.QueryInterface(out _swapChain));
        
        try
        {
            SilkMarshal.ThrowHResult(dxgiFactory->MakeWindowAssociation(windowHandle, DXGI_MWA_NO_ALT_ENTER));
            
            for (uint i = 0; i < _frameCount; i++)
            {
                SilkMarshal.ThrowHResult(_swapChain.GetBuffer(i, out ComPtr<ID3D12Resource> resource));
                _buffers[i] = new DXGISwapChainBuffer(this, i, resource);
            }
            _frameIndex = _swapChain.GetCurrentBackBufferIndex();

            SilkMarshal.ThrowHResult(_swapChain.SetMaximumFrameLatency(_frameCount - 1));
            _frameLatencyEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            _frameLatencyEvent.SafeWaitHandle.Dispose();
            _frameLatencyEvent.SafeWaitHandle = new SafeWaitHandle((nint)_swapChain.GetFrameLatencyWaitableObject(), true);
        }
        catch
        {
            Dispose();
            throw;
        }
    }
    
    public void WaitForFrameLatency() => _frameLatencyEvent.WaitOne();

    public void WaitForFrameFence() => _commandQueue.WaitForFence(_fenceValues[_frameIndex]);

    public void Present()
    {
        SilkMarshal.ThrowHResult(_swapChain.Present(_presentSyncInterval, _presentFlags));
        _fenceValues[_frameIndex] = _commandQueue.Signal();
        _frameIndex = _swapChain.GetCurrentBackBufferIndex();
    }
    
    public void Resize(uint width, uint height)
    {
        if (width == _swapChainDesc.Width && height == _swapChainDesc.Height) return;
        _commandQueue.Flush();
        
        _swapChainDesc.Width = Math.Max(width, 1);
        _swapChainDesc.Height = Math.Max(height, 1);
        
        foreach (var buffer in _buffers) 
            buffer.Reset();
        
        SilkMarshal.ThrowHResult(_swapChain.ResizeBuffers
        (
            _swapChainDesc.BufferCount, 
            _swapChainDesc.Width, 
            _swapChainDesc.Height, 
            _swapChainDesc.Format, 
            _swapChainDesc.Flags
        ));
        
        foreach (var buffer in _buffers)
            buffer.RefreshBufferResource();
        
        _frameIndex = _swapChain.GetCurrentBackBufferIndex();
    }
    
    public uint GetFrameCount() => _frameCount;
    public Vector2D<uint> GetFrameSize() => new(_swapChainDesc.Width, _swapChainDesc.Height);
    public uint GetCurrentFrameIndex() => _frameIndex;
    public DXGISwapChainBuffer GetBuffer(uint index) => _buffers[index];
    public DXGISwapChainBuffer GetCurrentBuffer() => GetBuffer(GetCurrentFrameIndex());
    public ref readonly SwapChainDesc1 GetSwapChainDesc() => ref _swapChainDesc;
    public IDXGISwapChain4* GetDXGISwapChain() => _swapChain.Handle;

    public void Dispose()
    {
        if (_swapChain.Handle == null) return;

        try
        {
            _commandQueue.Flush();
        }
        finally
        {
            _frameLatencyEvent.Dispose();
            
            foreach (var buffer in _buffers)
                buffer.Dispose();
            
            _swapChain.Dispose();
            _swapChain = default;
        }
    }
}
