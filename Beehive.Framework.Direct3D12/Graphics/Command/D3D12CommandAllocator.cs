using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Command;

public sealed class D3D12CommandAllocator : IDisposable
{
    private ComPtr<ID3D12CommandAllocator> _d3d12CommandAllocator;
    
    public CommandListType CommandListType { get; private set; }

    public unsafe D3D12CommandAllocator(ID3D12Device* device, CommandListType commandListType)
    {
        CommandListType = commandListType;
        SilkMarshal.ThrowHResult(device->CreateCommandAllocator(commandListType, out _d3d12CommandAllocator));
    }

    public void Reset() => SilkMarshal.ThrowHResult(_d3d12CommandAllocator.Reset());

    public unsafe ID3D12CommandAllocator* GetD3D12CommandAllocator() => _d3d12CommandAllocator.Handle;

    public void Dispose()
    {
        _d3d12CommandAllocator.Dispose();
        _d3d12CommandAllocator = default;
    }
}
