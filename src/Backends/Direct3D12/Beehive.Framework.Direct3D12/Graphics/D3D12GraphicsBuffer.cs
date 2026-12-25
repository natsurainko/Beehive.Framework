using Beehive.Framework.Direct3D12.Helpers;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics;

public class D3D12GraphicsBuffer(in ComPtr<ID3D12Resource> resource) : D3D12GraphicsResource(in resource)
{
    // GetGPUVirtualAddress is only valid for buffers; textures return NULL and
    // trigger the GetgpuvirtualaddressInvalidResourceDimension debug-layer warning.
    private readonly ulong _gpuAddress = resource.GetGPUVirtualAddress();

    public ulong GetGpuVirtualAddress() => _gpuAddress;

    public static unsafe D3D12GraphicsBuffer Create(ID3D12Device* device, ulong size, ResourceStates initialState,
        ResourceFlags flags = ResourceFlags.None, ulong alignment = 0, HeapProperties? heapProperties = null)
    {
        var resourceDesc = D3D12ResourceDesc.Buffer(size, flags, alignment);
        return Create(device, ref resourceDesc, initialState, heapProperties);
    }

    public static unsafe D3D12GraphicsBuffer Create(ID3D12Device* device, ref ResourceDesc resourceDesc,
        ResourceStates initialState, HeapProperties? heapProperties = null)
    {
        resourceDesc.Dimension = ResourceDimension.Buffer;
        HeapProperties heapPropertiesStruct = heapProperties ?? D3D12HeapProperties.Create();

        ComPtr<ID3D12Resource> resource = default;
        try
        {
            SilkMarshal.ThrowHResult
            (
                device->CreateCommittedResource
                (
                    &heapPropertiesStruct,
                    HeapFlags.None,
                    ref resourceDesc,
                    initialState,
                    null,
                    out resource
                )
            );
            var buffer = new D3D12GraphicsBuffer(in resource);
            // Transfer the COM reference to the buffer before disposing the temporary.
            resource = default;
            return buffer;
        }
        finally
        {
            resource.Dispose();
        }
    }
}
