using Beehive.Framework.Direct3D12.Rendering.Buffers;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Buffers;
using Beehive.Framework.Graphics.Command;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Graphics.Command;

public readonly unsafe struct D3D12CommandRecorder(ID3D12GraphicsCommandList5* cmd, CpuDescriptorHandle[] targetHandles) : ICommandRecorder
{
    public void ClearColorTarget(uint slot, in Vector4D<float> color)
    {
        fixed (float* ptr = &color.X)
            cmd->ClearRenderTargetView(targetHandles[slot], ptr, 0 , null);
    }

    public void ClearDepthTarget(uint slot, float depth)
        => cmd->ClearDepthStencilView(targetHandles[slot], ClearFlags.Depth, depth, 0, 0 , null);

    public void ClearStencilTarget(uint slot, byte stencil)
        => cmd->ClearDepthStencilView(targetHandles[slot], ClearFlags.Stencil, 0, stencil, 0 , null);

    public void ClearDepthStencilTarget(uint slot, float depth, byte stencil)
        => cmd->ClearDepthStencilView(targetHandles[slot], (ClearFlags)3, depth, stencil, 0 , null);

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
        
        cmd->IASetPrimitiveTopology(topology);
    }

    public void SetVertexBuffer<TVertex>(uint slot, VertexBuffer<TVertex> vertexBuffer, uint offset = 0) where TVertex : unmanaged
    {
        VertexBufferView bufferView = (vertexBuffer as D3D12VertexBuffer<TVertex>)!.BufferView;
        bufferView.BufferLocation += offset;
        bufferView.SizeInBytes -= offset;
        
        cmd->IASetVertexBuffers(slot, 1, ref bufferView);
    }

    public void SetIndexBuffer<TIndex>(IndexBuffer<TIndex> indexBuffer, uint offset = 0) where TIndex : unmanaged
    {
        IndexBufferView bufferView = (indexBuffer as D3D12IndexBuffer<TIndex>)!.BufferView;
        bufferView.BufferLocation += offset;
        bufferView.SizeInBytes -= offset;
        
        cmd->IASetIndexBuffer(ref bufferView);
    }

    public void DrawInstanced(uint vertexCountPerInstance, uint instanceCount, uint startVertexLocation, uint startInstanceLocation)
        => cmd->DrawInstanced(vertexCountPerInstance, instanceCount, startVertexLocation, startInstanceLocation);
    
    public void DrawIndexedInstanced(uint indexCountPerInstance, uint instanceCount, uint startIndexLocation, int baseVertexLocation, uint startInstanceLocation)
        => cmd->DrawIndexedInstanced(indexCountPerInstance, instanceCount, startIndexLocation, baseVertexLocation, startInstanceLocation);

    public void Dispatch(uint groupCountX, uint groupCountY, uint groupCountZ)
        => cmd->Dispatch(groupCountX, groupCountY, groupCountZ);

    public void DispatchIndirect(GraphicsBufferHandle argumentBuffer, uint offset = 0)
        => throw new NotImplementedException("DispatchIndirect requires an indirect command signature.");
}
