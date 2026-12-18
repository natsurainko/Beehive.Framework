using System.Runtime.CompilerServices;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Buffers;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering.Buffers;

/// <summary>
/// A GPU-written structured buffer bound as a shader storage buffer. The contents are
/// produced by shaders; CPU access and uploads are not supported.
/// </summary>
public sealed unsafe class GLRWStructuredBuffer<TData> : IDisposable where TData : unmanaged
{
    private readonly GL _gl;
    private readonly uint _buffer;
    private bool _disposed;

    public uint Count { get; }

    public GraphicsBufferHandle Handle => new(_buffer);

    public uint BufferHandle => _buffer;

    public GLRWStructuredBuffer(GL gl, uint elementCount)
    {
        _gl = gl;
        Count = elementCount;

        _buffer = _gl.CreateBuffer();
        _gl.NamedBufferData(
            _buffer,
            (nuint)((ulong)Unsafe.SizeOf<TData>() * elementCount),
            null,
            BufferUsageARB.DynamicDraw);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteBuffer(_buffer);
    }
}
