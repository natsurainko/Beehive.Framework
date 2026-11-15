using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Command;

public sealed unsafe class D3D12CommandQueue : IDisposable
{
    private readonly ID3D12Device* _device;
    private ComPtr<ID3D12CommandQueue> _commandQueue;
    private readonly CommandQueueDesc _commandQueueDesc;
    
    private ulong _fenceValue;
    private ComPtr<ID3D12Fence> _fence;
    
    public D3D12CommandQueue(in ComPtr<ID3D12CommandQueue> commandQueue)
    {
        _commandQueueDesc = commandQueue.GetDesc();
        _commandQueue = commandQueue;

        SilkMarshal.ThrowHResult(_commandQueue.GetDevice(out ComPtr<ID3D12Device> ppvDevice));
        _device = ppvDevice.Handle;
        ppvDevice.Dispose();
        
        SilkMarshal.ThrowHResult(_device->CreateFence(_fenceValue, FenceFlags.None, out _fence));
    }

    public D3D12CommandQueue(ID3D12Device* device, in CommandQueueDesc commandQueueDesc)
    {
        _device = device;
        _commandQueueDesc = commandQueueDesc;
        
        SilkMarshal.ThrowHResult(device->CreateCommandQueue(in _commandQueueDesc, out _commandQueue));
        SilkMarshal.ThrowHResult(_device->CreateFence(_fenceValue, FenceFlags.None, out _fence));
    }

    public ulong Signal()
    {
        SilkMarshal.ThrowHResult(_commandQueue.Signal(_fence, ++_fenceValue));
        return _fenceValue;
    }
    
    public bool IsFenceCompleted(ulong fenceValue) => _fence.GetCompletedValue() >= fenceValue;

    public void WaitForFence(ulong fenceValue)
    {
        if (IsFenceCompleted(fenceValue)) return;

        using EventWaitHandle fenceEvent = new(false, EventResetMode.AutoReset);
        SilkMarshal.ThrowHResult(_fence.SetEventOnCompletion(fenceValue, (void*)fenceEvent.SafeWaitHandle.DangerousGetHandle()));
        fenceEvent.WaitOne();
    }
    
    public ulong ExecuteCommandList(ID3D12CommandList* commandListPtr)
    {
        _commandQueue.ExecuteCommandLists(1, &commandListPtr);
        return Signal();
    }

    public ulong ExecuteCommandList(D3D12CommandList commandList)
    {
        var commandListPtr = (ID3D12CommandList*)commandList.GetD3D12GraphicsCommandList();
        _commandQueue.ExecuteCommandLists(1, &commandListPtr);
        return Signal();
    }

    public ulong ExecuteCommandLists(params D3D12CommandList[] commandLists)
    {
        Span<IntPtr> commandListPtrs = stackalloc IntPtr[commandLists.Length];
        for (var i = 0; i < commandLists.Length; i++)
        {
            commandListPtrs[i] = (IntPtr)commandLists[i].GetD3D12GraphicsCommandList();
        }

        fixed (IntPtr* commandListPtr = commandListPtrs)
        {
            _commandQueue.ExecuteCommandLists((uint)commandLists.Length, (ID3D12CommandList**)commandListPtr);
        }
        
        return Signal();
    }

    public void Flush() => WaitForFence(_fenceValue);
    
    public Task FlushAsync() => Task.Run(Flush);
    
    public ref readonly CommandQueueDesc GetCommandQueueDesc() => ref _commandQueueDesc;
    
    public ID3D12CommandQueue* GetD3D12CommandQueue() => _commandQueue.Handle;

    public void Dispose()
    {
        _commandQueue.Dispose();
        _commandQueue = default;
        _fence.Dispose();
        _fence = default;
    }
}
