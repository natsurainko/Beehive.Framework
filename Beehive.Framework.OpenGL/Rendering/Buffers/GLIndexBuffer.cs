using System.Runtime.CompilerServices;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering.Buffers;

public sealed class GLIndexBuffer<TIndex> : IndexBuffer<TIndex> where TIndex : unmanaged
{
    private readonly GL _gl;
    private readonly uint _buffer;

    internal GLIndexBuffer(GL gl, ReadOnlySpan<TIndex> data)
    {
        _gl = gl;
        _buffer = gl.CreateBuffer();
        gl.NamedBufferData(_buffer, data, BufferUsageARB.StaticDraw);

        Count = (uint)data.Length;
        Handle = new GraphicsBufferHandle(_buffer);
    }

    internal uint BufferHandle => _buffer;

    public override void Dispose() => _gl.DeleteBuffer(_buffer);
}
