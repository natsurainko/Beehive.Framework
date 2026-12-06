using System.Runtime.CompilerServices;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering.Buffers;

public sealed class GLVertexBuffer<TVertex> : VertexBuffer<TVertex> where TVertex : unmanaged
{
    private readonly GL _gl;
    private readonly uint _buffer;

    internal GLVertexBuffer(GL gl, ReadOnlySpan<TVertex> data)
    {
        _gl = gl;
        _buffer = gl.CreateBuffer();
        gl.NamedBufferData(_buffer, data, BufferUsageARB.StaticDraw);

        Count = (uint)data.Length;
        Stride = (uint)Unsafe.SizeOf<TVertex>();
        Handle = new GraphicsBufferHandle(_buffer);
    }

    internal uint BufferHandle => _buffer;

    public override void Dispose() => _gl.DeleteBuffer(_buffer);
}
