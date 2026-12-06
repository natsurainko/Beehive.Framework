using System.Runtime.CompilerServices;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.OpenGL.Rendering.Buffers;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics.Command;

/// <summary>
/// OpenGL command recorder. Clears target the currently bound framebuffer; drawing
/// supports one vertex buffer stream, an index buffer and instancing.
/// </summary>
public unsafe struct GLCommandRecorder(
    GL gl,
    uint vao = 0,
    GLVertexLayout? vertexLayout = null) : ICommandRecorder
{
    private PrimitiveType _primitiveType;
    private DrawElementsType _indexType;
    private uint _indexElementSize;
    private nint _indexBufferOffset;

    public void ClearColorTarget(uint slot, in Vector4D<float> color)
    {
        // Clear the draw buffer at the given index so every color attachment keeps
        // its own clear color, matching the Direct3D12 render target semantics.
        Vector4D<float> value = color;
        gl.ClearBuffer(GLEnum.Color, (int)slot, &value.X);
    }

    public void ClearDepthTarget(uint slot, float depth)
    {
        gl.ClearDepth(depth);
        gl.Clear(ClearBufferMask.DepthBufferBit);
    }

    public void ClearStencilTarget(uint slot, byte stencil)
    {
        gl.ClearStencil(stencil);
        gl.Clear(ClearBufferMask.StencilBufferBit);
    }

    public void ClearDepthStencilTarget(uint slot, float depth, byte stencil)
    {
        gl.ClearDepth(depth);
        gl.ClearStencil(stencil);
        gl.Clear(ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);
    }

    public void SetPrimitiveTopology(PrimitiveTopology primitiveTopology)
    {
        _primitiveType = primitiveTopology switch
        {
            PrimitiveTopology.PointList => PrimitiveType.Points,
            PrimitiveTopology.LineList => PrimitiveType.Lines,
            PrimitiveTopology.LineStrip => PrimitiveType.LineStrip,
            PrimitiveTopology.TriangleList => PrimitiveType.Triangles,
            PrimitiveTopology.TriangleStrip => PrimitiveType.TriangleStrip,
            _ => throw new ArgumentOutOfRangeException(nameof(primitiveTopology), primitiveTopology, null)
        };
    }

    public void SetVertexBuffer<TVertex>(uint slot, VertexBuffer<TVertex> vertexBuffer, uint offset = 0)
        where TVertex : unmanaged
    {
        if (slot != 0)
            throw new NotSupportedException("Only vertex buffer slot 0 is supported by the OpenGL command recorder.");

        if (vertexLayout is null)
            throw new NotSupportedException("The current pass does not declare an input layout.");

        if (vertexBuffer is not GLVertexBuffer<TVertex> buffer)
            throw new ArgumentException("The vertex buffer was not created by the OpenGL backend.", nameof(vertexBuffer));

        gl.VertexArrayVertexBuffer(vao, 0, buffer.BufferHandle, (nint)offset, vertexLayout.Stride);

        foreach (GLVertexAttribute attribute in vertexLayout.Attributes)
        {
            gl.VertexArrayAttribFormat(
                vao,
                attribute.Location,
                attribute.Components,
                VertexAttribType.Float,
                attribute.Normalized,
                attribute.Offset + offset);

            gl.VertexArrayAttribBinding(vao, attribute.Location, 0);
            gl.EnableVertexArrayAttrib(vao, attribute.Location);
        }
    }

    public void SetIndexBuffer<TIndex>(IndexBuffer<TIndex> indexBuffer, uint offset = 0)
        where TIndex : unmanaged
    {
        if (indexBuffer is not GLIndexBuffer<TIndex> buffer)
            throw new ArgumentException("The index buffer was not created by the OpenGL backend.", nameof(indexBuffer));

        gl.VertexArrayElementBuffer(vao, buffer.BufferHandle);

        _indexBufferOffset = (nint)offset;
        _indexElementSize = (uint)Unsafe.SizeOf<TIndex>();
        _indexType = typeof(TIndex) == typeof(ushort)
            ? DrawElementsType.UnsignedShort
            : typeof(TIndex) == typeof(uint)
                ? DrawElementsType.UnsignedInt
                : throw new NotSupportedException($"Index type '{typeof(TIndex).Name}' is not supported.");
    }

    public void DrawInstanced(uint vertexCountPerInstance, uint instanceCount, uint startVertexLocation, uint startInstanceLocation)
        => gl.DrawArraysInstanced(_primitiveType, (int)startVertexLocation, vertexCountPerInstance, instanceCount);

    public void DrawIndexedInstanced(uint indexCountPerInstance, uint instanceCount, uint startIndexLocation, int baseVertexLocation, uint startInstanceLocation)
        => gl.DrawElementsInstancedBaseVertex(
            _primitiveType,
            indexCountPerInstance,
            _indexType,
            (void*)(_indexBufferOffset + (nint)(startIndexLocation * _indexElementSize)),
            instanceCount,
            baseVertexLocation);

    public void Dispatch(uint groupCountX, uint groupCountY, uint groupCountZ)
        => gl.DispatchCompute(groupCountX, groupCountY, groupCountZ);

    public void DispatchIndirect(GraphicsBufferHandle argumentBuffer, uint offset = 0)
    {
        gl.BindBuffer(BufferTargetARB.DispatchIndirectBuffer, (uint)argumentBuffer.Handle);
        gl.DispatchComputeIndirect((nint)offset);
    }
}
