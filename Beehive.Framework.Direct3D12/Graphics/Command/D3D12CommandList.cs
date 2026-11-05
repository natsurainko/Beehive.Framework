using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Command;

public sealed class D3D12CommandList : IDisposable
{
    private ComPtr<ID3D12GraphicsCommandList5> _d3d12GraphicsCommandList;
    
    public CommandListType CommandListType { get; private set; }

    public unsafe D3D12CommandList(ID3D12Device5* device, CommandListType commandListType)
    {
        CommandListType = commandListType;
        SilkMarshal.ThrowHResult(device->CreateCommandList1
        (
            0,
            commandListType,
            CommandListFlags.None,
            out _d3d12GraphicsCommandList
        ));
    }

    public unsafe D3D12CommandList(
        ID3D12Device* device,
        D3D12CommandAllocator commandAllocator,
        CommandListType commandListType,
        ID3D12PipelineState* pipelineState = null)
    {
        CommandListType = commandListType;
        SilkMarshal.ThrowHResult(device->CreateCommandList
        (
            0,
            commandListType,
            commandAllocator.GetD3D12CommandAllocator(),
            pipelineState,
            SilkMarshal.GuidPtrOf<ID3D12GraphicsCommandList5>(),
            (void**)_d3d12GraphicsCommandList.GetAddressOf()
        ));
    }

    public unsafe void BeginCommand(D3D12CommandAllocator commandAllocator, ID3D12PipelineState* pPipelineState = null)
    {
        commandAllocator.Reset();
        SilkMarshal.ThrowHResult(_d3d12GraphicsCommandList.Reset(commandAllocator.GetD3D12CommandAllocator(), pPipelineState));
    }

    public void EndCommand() => SilkMarshal.ThrowHResult(_d3d12GraphicsCommandList.Close());
    
    public unsafe ID3D12GraphicsCommandList5* GetD3D12GraphicsCommandList() => _d3d12GraphicsCommandList.Handle;

    public void Dispose()
    {
        _d3d12GraphicsCommandList.Dispose();
        _d3d12GraphicsCommandList = default;
    }
}
