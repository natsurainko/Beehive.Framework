using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Descriptor;

// Single-slot allocator. Allocation and reclamation are not thread-safe.
public sealed class D3D12DescriptorHeap : IDisposable
{
    private ComPtr<ID3D12DescriptorHeap> _descriptorHeap;
    private readonly SortedSet<uint> _freeSlots = [];
    private bool _disposed;

    public DescriptorHeapType Type { get; }
    
    public uint MaxDescriptorHeapCount { get; }
    
    public bool ShaderVisible { get; }
    
    public uint DescriptorLength { get; }
    
    public CpuDescriptorHandle CpuHeapStartHandle { get; }
    
    public GpuDescriptorHandle? GpuHeapStartHandle { get; }
    
    public unsafe D3D12DescriptorHeap(
        ID3D12Device* device,
        DescriptorHeapType type,
        uint maxDescriptorsCount,
        bool shaderVisible = false)
    {
        Type = type;
        MaxDescriptorHeapCount = maxDescriptorsCount;
        ShaderVisible = shaderVisible;
        DescriptorLength = device->GetDescriptorHandleIncrementSize(type);

        // Empty categories have no native heap. Callers must not bind a null heap.
        if (maxDescriptorsCount == 0) return;

        DescriptorHeapDesc desc = new()
        {
            Type = type,
            NumDescriptors = maxDescriptorsCount,
            Flags = shaderVisible ? DescriptorHeapFlags.ShaderVisible : DescriptorHeapFlags.None,
        };
        
        SilkMarshal.ThrowHResult(device->CreateDescriptorHeap(&desc, out _descriptorHeap));
        CpuHeapStartHandle = _descriptorHeap.GetCPUDescriptorHandleForHeapStart();
        
        if (shaderVisible)
            GpuHeapStartHandle = _descriptorHeap.GetGPUDescriptorHandleForHeapStart();

        for (uint slot = 0; slot < maxDescriptorsCount; slot++)
            _freeSlots.Add(slot);
    }

    public void Allocate(out CpuDescriptorHandle cpuHandle, out GpuDescriptorHandle? gpuHandle)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_freeSlots.Count == 0)
            throw new InvalidOperationException("The descriptor heap is full.");

        uint slot = _freeSlots.Min;
        _freeSlots.Remove(slot);

        cpuHandle = CpuHeapStartHandle;
        cpuHandle.Ptr += (nuint)slot * DescriptorLength;
        gpuHandle = null;
        if (GpuHeapStartHandle is { } gpuStart)
        {
            gpuStart.Ptr += (ulong)slot * DescriptorLength;
            gpuHandle = gpuStart;
        }
    }

    // The caller must ensure that GPU work using this slot has finished before reclaiming it.
    public void Free(CpuDescriptorHandle cpuHandle)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (cpuHandle.Ptr < CpuHeapStartHandle.Ptr)
            throw new ArgumentException("The descriptor handle does not belong to this heap.", nameof(cpuHandle));

        nuint offset = cpuHandle.Ptr - CpuHeapStartHandle.Ptr;
        if (DescriptorLength == 0 || offset % DescriptorLength != 0 || offset / DescriptorLength >= MaxDescriptorHeapCount)
            throw new ArgumentException("The descriptor handle is unaligned or does not belong to this heap.", nameof(cpuHandle));

        uint slot = (uint)(offset / DescriptorLength);
        if (!_freeSlots.Add(slot))
            throw new InvalidOperationException("The descriptor slot is already free.");
    }

    public unsafe ID3D12DescriptorHeap* GetDescriptorHeap() => _descriptorHeap.Handle;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _descriptorHeap.Dispose();
        _descriptorHeap = default;
        _freeSlots.Clear();
    }
}
