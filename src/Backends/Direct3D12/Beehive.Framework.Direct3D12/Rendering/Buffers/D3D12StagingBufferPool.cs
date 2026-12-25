using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Direct3D12.Helpers;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Range = Silk.NET.Direct3D12.Range;

namespace Beehive.Framework.Direct3D12.Rendering.Buffers;

public readonly unsafe struct D3D12StagingAllocation
{
    public ID3D12Resource* Resource { get; }
    public void* CpuPointer { get; }
    public ulong Offset { get; }
    public ulong Size { get; }

    internal D3D12StagingAllocation(ID3D12Resource* resource, void* cpuPointer, ulong offset, ulong size)
    {
        Resource = resource;
        CpuPointer = cpuPointer;
        Offset = offset;
        Size = size;
    }
}

public unsafe class D3D12StagingBufferPool : IDisposable
{
    private readonly D3D12GraphicsBuffer _buffer;
    private readonly void* _mappedPointer;
    private readonly D3D12CommandQueue _commandQueue;
    private readonly ulong _capacity;
    private readonly Queue<SubmittedBatch> _submittedBatches = [];
    private ulong _writePosition;
    private ulong _committedPosition;
    private ulong _reclaimPosition;
    private bool _disposed;

    private readonly record struct SubmittedBatch(ulong EndPosition, ulong FenceValue);

    public D3D12StagingBufferPool(ID3D12Device* device, D3D12CommandQueue commandQueue, ulong totalSize = 8UL * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfZero(totalSize);
        _commandQueue = commandQueue;
        _capacity = totalSize;

        _buffer = D3D12GraphicsBuffer.Create(
            device,
            totalSize,
            ResourceStates.GenericRead,
            heapProperties: D3D12HeapProperties.Create(HeapType.Upload)
        );
        
        Range readRange = new(0, 0);
        void* ptr = null;
        SilkMarshal.ThrowHResult(_buffer.GetResource()->Map(0, &readRange, &ptr));
        _mappedPointer = ptr;
    }

    /// <summary>
    /// Allocates a contiguous range. Calls must be serialized with Commit and command submission.
    /// The returned memory remains reserved until its submission fence completes.
    /// </summary>
    public D3D12StagingAllocation Allocate(ulong size, ulong alignment = 1)
    {
        ArgumentOutOfRangeException.ThrowIfZero(size);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, _capacity);
        ArgumentOutOfRangeException.ThrowIfZero(alignment);

        ReclaimCompleted();

        while (true)
        {
            // An empty ring can restart at zero without wasting the remaining tail.
            if (_reclaimPosition == _writePosition)
            {
                _writePosition = 0;
                _committedPosition = 0;
                _reclaimPosition = 0;
            }

            ulong offset = _writePosition % _capacity;
            ulong remainder = offset % alignment;
            ulong padding = remainder == 0 ? 0 : alignment - remainder;
            ulong remaining = _capacity - offset;

            // Keep each allocation within one physical buffer range.
            if (padding > remaining || size > remaining - padding)
                padding = remaining;

            ulong endPosition = checked(_writePosition + padding + size);
            if (endPosition - _reclaimPosition <= _capacity)
            {
                ulong allocationOffset = (_writePosition + padding) % _capacity;
                _writePosition = endPosition;

                return new D3D12StagingAllocation(
                    _buffer.GetResource(),
                    (byte*)_mappedPointer + allocationOffset,
                    allocationOffset,
                    size);
            }

            if (!_submittedBatches.TryPeek(out var batch))
                throw new InvalidOperationException("The staging buffer is full of uncommitted allocations.");

            _commandQueue.WaitForFence(batch.FenceValue);
            ReclaimCompleted();
        }
    }

    /// <summary>
    /// Associates all pending allocations with a fence signaled after their commands on this pool's queue.
    /// </summary>
    public void Commit(ulong fenceValue)
    {
        if (_committedPosition == _writePosition) return;

        _submittedBatches.Enqueue(new SubmittedBatch(_writePosition, fenceValue));
        _committedPosition = _writePosition;
    }

    public void ReclaimCompleted()
    {
        while (_submittedBatches.TryPeek(out var batch)
               && _commandQueue.IsFenceCompleted(batch.FenceValue))
        {
            _submittedBatches.Dequeue();
            _reclaimPosition = batch.EndPosition;
        }
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        // The owner must ensure that the GPU has finished using this pool before disposal.
        _buffer.Dispose();
        _submittedBatches.Clear();
    }
}
