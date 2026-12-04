using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Descriptor;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Rendering.Buffers;

public interface ID3D12StructuredBufferData<TData> where TData : unmanaged
{
    ref readonly D3D12StructuredBufferStorage<TData> Storage { get; }
    
    void Initialize(uint count);

    void SetIndex(uint index);
}

public sealed class D3D12StructuredBufferStorage<TData> where TData : unmanaged
{
    private readonly TData[] _data;

    private int _dirtyStart;
    private int _dirtyEnd;

    public int Count => _data.Length;

    public D3D12StructuredBufferStorage(int count)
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

public unsafe class D3D12StructuredBuffer<TWrapper, TData> : IStructuredBuffer<TWrapper>, IDisposable
    where TWrapper : class, ID3D12StructuredBufferData<TData>, new()
    where TData : unmanaged
{
    private readonly D3D12GraphicsBuffer _buffer;
    private readonly TWrapper _wrapper;
    private bool _disposed;
    
    public uint Count { get; }

    public TWrapper this[uint index]
    {
        get
        {
            _wrapper.SetIndex(index);
            return _wrapper;
        }
    }

    public D3D12StructuredBuffer(ID3D12Device* device, uint elementCount)
    {
        Count = elementCount;

        _wrapper = new TWrapper();
        _wrapper.Initialize(elementCount);
        _buffer = D3D12GraphicsBuffer.Create(
            device,
            (ulong)(sizeof(TData) * elementCount),
            ResourceStates.Common
        );
    }
    
    public D3D12GraphicsBuffer GetRenderBuffer() => _buffer;

    public ulong GetGpuVirtualAddress() => _buffer.GetGpuVirtualAddress();

    /// <summary>Creates a structured-buffer shader-resource view for this buffer.</summary>
    public unsafe void CreateShaderResourceView(ID3D12Device* device, CpuDescriptorHandle handle)
    {
        ShaderResourceViewDesc desc = new()
        {
            Format = Format.FormatUnknown,
            ViewDimension = SrvDimension.Buffer,
            Shader4ComponentMapping = D3D12DescriptorHeap.DefaultShader4ComponentMapping
        };
        desc.Anonymous.Buffer.FirstElement = 0;
        desc.Anonymous.Buffer.NumElements = Count;
        desc.Anonymous.Buffer.StructureByteStride = (uint)sizeof(TData);

        device->CreateShaderResourceView(_buffer.GetResource(), ref desc, handle);
    }
    
    public void Upload(ID3D12GraphicsCommandList5* commandList, D3D12StagingBufferPool stagingBufferPool)
    {
        if (!_wrapper.Storage.TryGetDirtyRange(out int start, out int count)) return;
    
        ulong stride = (ulong)sizeof(TData);
        ulong byteSize = unchecked((ulong)count * stride);
        ulong destinationOffset = unchecked((ulong)start * stride);
    
        var allocation = stagingBufferPool.Allocate(byteSize);
        var elementSpan = _wrapper.Storage.GetSpan(start, count);
        
        Unsafe.CopyBlock(
            allocation.CpuPointer,
            Unsafe.AsPointer(ref MemoryMarshal.GetReference(elementSpan)),
            unchecked((uint)byteSize)
        );
    
        commandList->CopyBufferRegion(
            _buffer.GetResource(),
            destinationOffset,
            allocation.Resource,
            allocation.Offset,
            byteSize
        );
        
        _wrapper.Storage.ClearDirty();
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        _buffer.Dispose();
    }
}
