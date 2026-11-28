using Beehive.Framework.Direct3D12.Graphics.Command;
using Microsoft.Win32.SafeHandles;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using static Beehive.Framework.Direct3D12.Constants;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed unsafe class DXGISwapChain : IDisposable
{
    private readonly ID3D12Device10* _device;
    private readonly D3D12CommandQueue _commandQueue;
    
    private ComPtr<IDXGISwapChain4> _swapChain;
    
    private readonly DXGISwapChainBuffer[] _buffers;
    private readonly ulong[] _fenceValues;
    private SwapChainDesc1 _swapChainDesc;
    
    private readonly uint _frameCount;
    private uint _frameIndex;

    private EventWaitHandle _frameLatencyEvent;
    
    private uint _presentFlags = 0;
    private uint _presentSyncInterval = 1;

    public bool EnableVSync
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

    public DXGISwapChain(D3D12CommandQueue commandQueue, IDXGIFactory7* dxgiFactory, IWindow window, in SwapChainDesc1 swapChainDesc)
    {
        _commandQueue = commandQueue;
        _swapChainDesc = swapChainDesc;
        _swapChainDesc.Flags |= (uint)SwapChainFlag.FrameLatencyWaitableObject;
        _swapChainDesc.Width = (uint)window.Size.X;
        _swapChainDesc.Height = (uint)window.Size.Y;
        
        SilkMarshal.ThrowHResult(_commandQueue.GetD3D12CommandQueue()->GetDevice(out ComPtr<ID3D12Device10> ppvDevice));
        _device = ppvDevice.Handle;
        ppvDevice.Dispose();
        
        if (commandQueue.GetCommandQueueDesc().Type != CommandListType.Direct)
            throw new ArgumentException("Presentation requires a Direct command queue.", nameof(commandQueue));

        IntPtr windowHandle = window.Native?.Win32?.Hwnd ?? throw new InvalidOperationException();
        if (windowHandle == IntPtr.Zero) 
            throw new ArgumentException("An initialized window handle is required.", nameof(windowHandle));
        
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
        
        SilkMarshal.ThrowHResult(baseSwapChain.QueryInterface(out _swapChain));
        SilkMarshal.ThrowHResult(dxgiFactory->MakeWindowAssociation(windowHandle, DXGI_MWA_NO_ALT_ENTER));

        _frameCount = _swapChainDesc.BufferCount;
        _frameIndex = _swapChain.GetCurrentBackBufferIndex();
        _buffers = new DXGISwapChainBuffer[_frameCount];
        _fenceValues = new ulong[_frameCount];

        for (uint i = 0; i < _frameCount; i++)
        {
            _swapChain.GetBuffer(i, out ComPtr<ID3D12Resource> resource);
            _buffers[i] = new DXGISwapChainBuffer(this, i, resource);
        }
        
        _swapChain.SetMaximumFrameLatency(_frameCount - 1);
        
        _frameLatencyEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
        _frameLatencyEvent.SafeWaitHandle.Dispose();
        _frameLatencyEvent.SafeWaitHandle = new SafeWaitHandle((IntPtr)_swapChain.GetFrameLatencyWaitableObject(), true);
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
            _swapChainDesc.Flags)
        );
        
        _frameIndex = _swapChain.GetCurrentBackBufferIndex();
        foreach (var buffer in _buffers)
            buffer.RefreshBufferResource();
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
        foreach (var buffer in _buffers) 
            buffer.Dispose();
        
        Array.Clear(_buffers);
        Array.Clear(_fenceValues);
        
        _swapChain.Dispose();
        _swapChain = default;
    }
}
