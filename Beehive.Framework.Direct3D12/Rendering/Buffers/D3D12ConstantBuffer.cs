using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Helpers;
using Beehive.Framework.Rendering.Buffers;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Range = Silk.NET.Direct3D12.Range;

namespace Beehive.Framework.Direct3D12.Rendering.Buffers;

public interface ID3D12ConstantBufferData<TData> where TData : unmanaged
{
    ref readonly TData Data { get; }
}

public unsafe class D3D12ConstantBuffer<TWrapper, TData> : IConstantBuffer<TWrapper>, IDisposable
    where TWrapper : class, ID3D12ConstantBufferData<TData>, new()
    where TData : unmanaged
{
    private readonly TData*[] _mappedPointers;
    private readonly D3D12GraphicsBuffer[] _buffers;
    private bool _disposed;
    
    private uint _currentFrameIndex;
    
    public uint BufferCount { get; }
    
    public TWrapper Value { get; }

    public D3D12ConstantBuffer(ID3D12Device* device, uint bufferCount)
    {
        BufferCount = bufferCount;
        Value = new TWrapper();
        
        _mappedPointers = new TData*[bufferCount];
        _buffers = new D3D12GraphicsBuffer[bufferCount];

        for (int i = 0; i < bufferCount; i++)
        {
            _buffers[i] = D3D12GraphicsBuffer.Create(
                device,
                (ulong)((sizeof(TData) + 255) & ~255),
                ResourceStates.GenericRead,
                heapProperties: D3D12HeapProperties.Create(HeapType.Upload)
            );

            Range readRange = new(0, 0);
            void* ptr = null;
            SilkMarshal.ThrowHResult(_buffers[i].GetResource()->Map(0, &readRange, &ptr));
            _mappedPointers[i] = (TData*)ptr;
        }
    }
    
    public D3D12GraphicsBuffer GetRenderBuffer(uint frameIndex) => _buffers[frameIndex];

    public ulong GetGpuVirtualAddress() => _buffers[_currentFrameIndex].GetGpuVirtualAddress(); 
    
    public void Upload(uint frameIndex)
    {
        ref readonly TData snapshot = ref Value.Data;
        *_mappedPointers[frameIndex] = snapshot;
        _currentFrameIndex = frameIndex;
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        foreach (var buffer in _buffers)
            buffer.Dispose();
        
        Array.Clear(_buffers);
        Array.Clear(_mappedPointers);
    }
}
