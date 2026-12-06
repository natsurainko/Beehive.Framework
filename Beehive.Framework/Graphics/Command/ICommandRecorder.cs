using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Maths;

namespace Beehive.Framework.Graphics.Command;

public interface ICommandRecorder
{
    void ClearColorTarget(uint slot,in Vector4D<float> color);

    void ClearDepthTarget(uint slot, float depth);

    void ClearStencilTarget(uint slot, byte stencil);

    void ClearDepthStencilTarget(uint slot, float depth, byte stencil);
    
    void SetPrimitiveTopology(PrimitiveTopology primitiveTopology);
    
    void SetVertexBuffer<TVertex>(uint slot, VertexBuffer<TVertex> vertexBuffer, uint offset = 0) where TVertex : unmanaged;
    
    void SetIndexBuffer<TIndex>(IndexBuffer<TIndex> indexBuffer, uint offset = 0) where TIndex : unmanaged;

    void DrawInstanced(uint vertexCountPerInstance, uint instanceCount, uint startVertexLocation, uint startInstanceLocation);

    void DrawIndexedInstanced(uint indexCountPerInstance, uint instanceCount, uint startIndexLocation, int baseVertexLocation, uint startInstanceLocation);
    
    void Dispatch(uint groupCountX, uint groupCountY, uint groupCountZ);

    void DispatchIndirect(GraphicsBufferHandle argumentBuffer, uint offset = 0);
}
