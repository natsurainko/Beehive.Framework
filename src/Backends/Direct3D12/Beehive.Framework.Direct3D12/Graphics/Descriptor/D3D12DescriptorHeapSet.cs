using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Descriptor;

public sealed class D3D12DescriptorHeapSet : IDisposable
{
    private readonly D3D12DescriptorHeap[] _descriptorHeaps;
    
    public D3D12DescriptorHeap this[int index] => _descriptorHeaps[index];

    public D3D12DescriptorHeap this[DescriptorHeapType type] => type switch
    {
        DescriptorHeapType.CbvSrvUav => _descriptorHeaps[0],
        DescriptorHeapType.Sampler => _descriptorHeaps[1],
        DescriptorHeapType.Rtv => _descriptorHeaps[2],
        DescriptorHeapType.Dsv => _descriptorHeaps[3],
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public unsafe D3D12DescriptorHeapSet(ID3D12Device* device,
        uint cbvSrvUavCount = 1,
        uint samplerCount = 1,
        uint rtvCount = 1,
        uint dsvCount = 1)
    {
        // The shader-visible heaps are always bound together, so they must exist
        // even when no descriptors of that category were requested.
        cbvSrvUavCount = Math.Max(cbvSrvUavCount, 1);
        samplerCount = Math.Max(samplerCount, 1);

        _descriptorHeaps = new D3D12DescriptorHeap[4];
        try
        {
            _descriptorHeaps[0] = new D3D12DescriptorHeap(device, DescriptorHeapType.CbvSrvUav, cbvSrvUavCount, true);
            _descriptorHeaps[1] = new D3D12DescriptorHeap(device, DescriptorHeapType.Sampler, samplerCount, true);
            _descriptorHeaps[2] = new D3D12DescriptorHeap(device, DescriptorHeapType.Rtv, rtvCount);
            _descriptorHeaps[3] = new D3D12DescriptorHeap(device, DescriptorHeapType.Dsv, dsvCount);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (var descriptorHeap in _descriptorHeaps)
            descriptorHeap?.Dispose();
    }
}
