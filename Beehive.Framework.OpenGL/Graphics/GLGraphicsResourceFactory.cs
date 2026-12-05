using Beehive.Framework.Graphics;
using Beehive.Framework.OpenGL.Rendering.Buffers;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>Resource factory handed to passes during initialization.</summary>
public sealed class GLGraphicsResourceFactory(GL gl) : IGraphicsResourceFactory
{
    public GL GetGL() => gl;

    public VertexBuffer<TVertex> CreateVertexBuffer<TVertex>(ReadOnlySpan<TVertex> data)
        where TVertex : unmanaged
        => new GLVertexBuffer<TVertex>(gl, data);

    public IndexBuffer<TIndex> CreateIndexBuffer<TIndex>(ReadOnlySpan<TIndex> data)
        where TIndex : unmanaged
        => new GLIndexBuffer<TIndex>(gl, data);
}
