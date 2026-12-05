using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Descriptor;

// Single-slot allocator. Allocation and reclamation are not thread-safe.
public sealed class D3D12DescriptorHeap : IDisposable
{
    // D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING: identity swizzle with the always-set bit.
    public const uint DefaultShader4ComponentMapping = 0x1688;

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

        GetHandles(slot, out cpuHandle, out gpuHandle);
    }

    /// <summary>Allocates <paramref name="count"/> contiguous descriptors, as required by a descriptor table.</summary>
    public void AllocateRange(uint count, out CpuDescriptorHandle cpuHandle, out GpuDescriptorHandle? gpuHandle)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfZero(count);

        if (count > MaxDescriptorHeapCount)
            throw new InvalidOperationException("The descriptor heap is full.");

        uint rangeStart = 0;
        uint rangeLength = 0;
        bool found = false;

        foreach (uint slot in _freeSlots)
        {
            if (rangeLength > 0 && slot == rangeStart + rangeLength)
            {
                rangeLength++;
            }
            else
            {
                rangeStart = slot;
                rangeLength = 1;
            }

            if (rangeLength == count)
            {
                found = true;
                break;
            }
        }

        if (!found)
            throw new InvalidOperationException(
                "The descriptor heap does not contain a contiguous range of free descriptors.");

        for (uint i = 0; i < count; i++)
            _freeSlots.Remove(rangeStart + i);

        GetHandles(rangeStart, out cpuHandle, out gpuHandle);
    }

    /// <summary>Returns the CPU handle of the descriptor at <paramref name="index"/> within a range.</summary>
    public CpuDescriptorHandle GetCpuHandle(CpuDescriptorHandle start, uint index)
    {
        CpuDescriptorHandle handle = start;
        handle.Ptr += (nuint)index * DescriptorLength;
        return handle;
    }

    private void GetHandles(uint slot, out CpuDescriptorHandle cpuHandle, out GpuDescriptorHandle? gpuHandle)
    {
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
