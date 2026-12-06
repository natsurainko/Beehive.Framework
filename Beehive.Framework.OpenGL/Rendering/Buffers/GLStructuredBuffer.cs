using System.Runtime.CompilerServices;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Rendering.Buffers;

public interface IGLStructuredBufferData<TData> where TData : unmanaged
{
    ref readonly GLStructuredBufferStorage<TData> Storage { get; }

    void Initialize(uint count);

    void SetIndex(uint index);
}

public sealed class GLStructuredBufferStorage<TData> where TData : unmanaged
{
    private readonly TData[] _data;

    private int _dirtyStart;
    private int _dirtyEnd;

    public int Count => _data.Length;

    public GLStructuredBufferStorage(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _data = new TData[count];

        _dirtyStart = 0;
        _dirtyEnd = count;
    }

    public ref readonly TData Read(int index) => ref _data[index];

    public ref TData Write(int index)
    {
        ref TData element = ref _data[index];
        _dirtyStart = Math.Min(_dirtyStart, index);
        _dirtyEnd = Math.Max(_dirtyEnd, index + 1);
        return ref element;
    }

    internal bool TryGetDirtyRange(out int start, out int count)
    {
        start = _dirtyStart;
        count = _dirtyEnd - _dirtyStart;
        return count > 0;
    }

    internal ReadOnlySpan<TData> GetSpan(int start, int count) => _data.AsSpan(start, count);

    internal void ClearDirty()
    {
        _dirtyStart = _data.Length;
        _dirtyEnd = 0;
    }
}

/// <summary>
/// A CPU-updated structured buffer bound as a shader storage buffer. Dirty ranges are
/// uploaded with <see cref="Upload"/> before the frame is drawn.
/// </summary>
public sealed unsafe class GLStructuredBuffer<TWrapper, TData> : IStructuredBuffer<TWrapper>, IDisposable
    where TWrapper : class, IGLStructuredBufferData<TData>, new()
    where TData : unmanaged
{
    private readonly GL _gl;
    private readonly uint _buffer;
    private readonly TWrapper _wrapper;
    private bool _disposed;

    public uint Count { get; }

    public GraphicsBufferHandle Handle => new(_buffer);

    public uint BufferHandle => _buffer;

    public TWrapper this[uint index]
    {
        get
        {
            _wrapper.SetIndex(index);
            return _wrapper;
        }
    }

    public GLStructuredBuffer(GL gl, uint elementCount)
    {
        _gl = gl;
        Count = elementCount;

        _wrapper = new TWrapper();
        _wrapper.Initialize(elementCount);

        _buffer = _gl.CreateBuffer();
        _gl.NamedBufferData(
            _buffer,
            (nuint)((ulong)Unsafe.SizeOf<TData>() * elementCount),
            null,
            BufferUsageARB.DynamicDraw);
    }

    public void Upload()
    {
        if (!_wrapper.Storage.TryGetDirtyRange(out int start, out int count)) return;

        ReadOnlySpan<TData> span = _wrapper.Storage.GetSpan(start, count);
        nint offset = (nint)((nuint)start * (nuint)Unsafe.SizeOf<TData>());

        _gl.NamedBufferSubData(_buffer, offset, span);
        _wrapper.Storage.ClearDirty();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteBuffer(_buffer);
    }
}
