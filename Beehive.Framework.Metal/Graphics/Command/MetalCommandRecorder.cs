using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Metal.Rendering;
using Beehive.Framework.Metal.Rendering.Buffers;
using Beehive.Framework.Rendering.Buffers;
using Metal.NET;
using Silk.NET.Maths;

namespace Beehive.Framework.Metal.Graphics.Command;

public struct MetalCommandRecorder(MetalPass pass) : ICommandRecorder
{
    private readonly record struct IndexBufferBinding(MTLBuffer Buffer, MTLIndexType Type, nuint Offset, nuint Stride);

    private MTLPrimitiveType _primitiveType = MTLPrimitiveType.Triangle;
    private IndexBufferBinding _indices;

    public void ClearColorTarget(uint slot, in Vector4D<float> color)
        => pass.ClearColor(slot, new MTLClearColor(color.X, color.Y, color.Z, color.W));

    public void ClearDepthTarget(uint slot, float depth)
        => pass.ClearDepthStencil(slot, depth, null);

    public void ClearStencilTarget(uint slot, byte stencil)
        => pass.ClearDepthStencil(slot, null, stencil);

    public void ClearDepthStencilTarget(uint slot, float depth, byte stencil)
        => pass.ClearDepthStencil(slot, depth, stencil);

    public void SetPrimitiveTopology(PrimitiveTopology primitiveTopology)
    {
        _primitiveType = primitiveTopology switch
        {
            PrimitiveTopology.TriangleStrip => MTLPrimitiveType.TriangleStrip,
            PrimitiveTopology.TriangleList => MTLPrimitiveType.Triangle,
            PrimitiveTopology.PointList => MTLPrimitiveType.Point,
            PrimitiveTopology.LineList => MTLPrimitiveType.Line,
            PrimitiveTopology.LineStrip => MTLPrimitiveType.LineStrip,
            _ => throw new ArgumentOutOfRangeException(nameof(primitiveTopology), primitiveTopology, null)
        };
    }

    public void SetVertexBuffer<TVertex>(uint slot, VertexBuffer<TVertex> vertexBuffer, uint offset = 0) where TVertex : unmanaged
        => pass.SetVertexBuffer(slot, ((MetalVertexBuffer<TVertex>)vertexBuffer).Buffer, offset);

    public void SetIndexBuffer<TIndex>(IndexBuffer<TIndex> indexBuffer, uint offset = 0) where TIndex : unmanaged
    {
        var metalIndexBuffer = (MetalIndexBuffer<TIndex>)indexBuffer;
        nuint stride = metalIndexBuffer.Type == MTLIndexType.UInt16 ? 2u : 4u;
        _indices = new IndexBufferBinding(metalIndexBuffer.Buffer, metalIndexBuffer.Type, offset, stride);
    }

    public void DrawInstanced(uint vertexCountPerInstance, uint instanceCount, uint startVertexLocation, uint startInstanceLocation)
        => pass.GetRenderEncoder().DrawPrimitives(_primitiveType, startVertexLocation,
            vertexCountPerInstance, instanceCount, startInstanceLocation);

    public void DrawIndexedInstanced(uint indexCountPerInstance, uint instanceCount, uint startIndexLocation,
        int baseVertexLocation, uint startInstanceLocation)
    {
        if (_indices.Buffer.IsNull)
            throw new InvalidOperationException("SetIndexBuffer must precede an indexed draw.");

        nuint offset = checked(_indices.Offset + _indices.Stride * startIndexLocation);
        pass.GetRenderEncoder().DrawIndexedPrimitives(_primitiveType, indexCountPerInstance, _indices.Type,
            _indices.Buffer, offset, instanceCount, baseVertexLocation, startInstanceLocation);
    }

    public void Dispatch(uint groupCountX, uint groupCountY, uint groupCountZ)
        => pass.ComputeEncoder.DispatchThreadgroups(new MTLSize(groupCountX, groupCountY, groupCountZ), pass.Threads);

    public void DispatchIndirect(GraphicsBufferHandle argumentBuffer, uint offset = 0)
        => pass.ComputeEncoder.DispatchThreadgroups(new MTLBuffer((nint)argumentBuffer.Handle), offset, pass.Threads);
}
