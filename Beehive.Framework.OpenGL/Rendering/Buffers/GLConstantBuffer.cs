using System.Runtime.InteropServices;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering.Buffers;

public interface IGLConstantBufferData<TData> where TData : unmanaged
{
    ref TData Data { get; }
}

/// <summary>
/// A CPU-updated uniform buffer. The data layout is the generated constant-buffer layout,
/// uploaded with <see cref="Upload"/> before the frame is drawn.
/// </summary>
public sealed unsafe class GLConstantBuffer<TWrapper, TData> : IConstantBuffer<TWrapper>, IDisposable
    where TWrapper : class, IGLConstantBufferData<TData>, new()
    where TData : unmanaged
{
    private readonly GL _gl;
    private readonly uint _buffer;
    private bool _disposed;

    public TWrapper Value { get; }

    public uint Handle => _buffer;

    public GLConstantBuffer(GL gl)
    {
        _gl = gl;
        Value = new TWrapper();

        // std140 uniform blocks are aligned to 16 bytes.
        nuint size = (nuint)((sizeof(TData) + 15) & ~15);

        _buffer = _gl.CreateBuffer();
        _gl.NamedBufferData(_buffer, size, null, BufferUsageARB.DynamicDraw);
    }

    public void Upload()
    {
        ReadOnlySpan<TData> data = MemoryMarshal.CreateReadOnlySpan(ref Value.Data, 1);

        _gl.NamedBufferSubData(_buffer, 0, data);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteBuffer(_buffer);
    }
}
