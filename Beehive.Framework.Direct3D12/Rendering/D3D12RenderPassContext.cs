using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Rendering;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Rendering;

public unsafe partial class D3D12RenderPassContext : IRenderPassContext
{
    private bool _disposed;
    
    private readonly ID3D12GraphicsCommandList5* _cmd;
    private readonly D3D12CommandList _commandList;
    private readonly D3D12CommandQueue _commandQueue;
    private D3D12CommandAllocator[] _commandAllocators;
    private CpuDescriptorHandle[] _targetHandles = [];

    public D3D12RenderPassContext(D3D12GraphicsDevice graphicsDevice, D3D12CommandQueue commandQueue, uint frameCount)
    {
        _commandQueue = commandQueue;
        _commandAllocators = new D3D12CommandAllocator[frameCount];
        for (uint i = 0; i < frameCount; i++)
            _commandAllocators[i] = graphicsDevice.CreateCommandAllocator(CommandListType.Direct);
            
        _commandList = graphicsDevice.CreateCommandList(CommandListType.Direct);
        _cmd = _commandList.GetD3D12GraphicsCommandList();
    }

    public void BeginCommand(uint frameIndex, out ID3D12GraphicsCommandList5* commandList)
    {
        _commandList.BeginCommand(_commandAllocators[frameIndex]);
        commandList = _cmd;
    }

    public void EndCommand() => _commandList.EndCommand();
    
    public ulong ExecuteCommand() => _commandQueue.ExecuteCommandList(_commandList);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        _commandList.Dispose();
        
        foreach (var allocator in _commandAllocators)
            allocator.Dispose();
        
        _commandAllocators = [];
    }
}

public unsafe partial class D3D12RenderPassContext
{
    /// <summary>
    /// User-side code should never call this method manually.
    /// </summary>
    public void SetTargets(CpuDescriptorHandle[] targetHandles) => _targetHandles = targetHandles;

    public void ClearColorTarget(uint slot, in Vector4D<float> color)
    {
        fixed (float* ptr = &color.X)
            _cmd->ClearRenderTargetView(_targetHandles[slot], ptr, 0 , null);
    }

    public void ClearDepthTarget(uint slot, float depth) 
        => _cmd->ClearDepthStencilView(_targetHandles[slot], ClearFlags.Depth, depth, 0, 0 , null);

    public void ClearStencilTarget(uint slot, byte stencil) 
        => _cmd->ClearDepthStencilView(_targetHandles[slot], ClearFlags.Depth, 0, stencil, 0 , null);

    public void ClearDepthStencilTarget(uint slot, float depth, byte stencil)
        => _cmd->ClearDepthStencilView(_targetHandles[slot], ClearFlags.Depth, depth, stencil, 0 , null);

    public void SetPrimitiveTopology(PrimitiveTopology primitiveTopology)
    {
        var topology = primitiveTopology switch
        {
            PrimitiveTopology.TriangleStrip => D3DPrimitiveTopology.D3DPrimitiveTopologyTrianglestrip,
            PrimitiveTopology.TriangleList => D3DPrimitiveTopology.D3DPrimitiveTopologyTrianglelist,
            PrimitiveTopology.PointList => D3DPrimitiveTopology.D3DPrimitiveTopologyPointlist,
            PrimitiveTopology.LineList => D3DPrimitiveTopology.D3DPrimitiveTopologyLinelist,
            PrimitiveTopology.LineStrip => D3DPrimitiveTopology.D3DPrimitiveTopologyLinestrip,
            _ => throw new ArgumentOutOfRangeException(nameof(primitiveTopology), primitiveTopology, null)
        };
        
        _cmd->IASetPrimitiveTopology(topology);
    }

    public void Draw()
    {
        throw new NotImplementedException();
    }

    public void DrawIndexed()
    {
        throw new NotImplementedException();
    }

    public void DrawIndirect()
    {
        throw new NotImplementedException();
    }

    public void DrawInstanced(uint vertexCountPerInstance, uint instanceCount, uint startVertexLocation, uint startInstanceLocation) 
        => _cmd->DrawInstanced(vertexCountPerInstance, instanceCount, startVertexLocation, startInstanceLocation);

    public void Dispatch()
    {
        throw new NotImplementedException();
    }

    public void DispatchIndirect()
    {
        throw new NotImplementedException();
    }

    public void FillBuffer()
    {
        throw new NotImplementedException();
    }
}
