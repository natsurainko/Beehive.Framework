using Beehive.Framework.Direct3D12.Helpers;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Rendering;

public class D3D12RenderBuffer(in ComPtr<ID3D12Resource> resource)
    : D3D12RenderResource(RenderResourceKind.Buffer, in resource)
{
    public static unsafe D3D12RenderBuffer Create(ID3D12Device* device, ulong size, ResourceStates initialState,
        ResourceFlags flags = ResourceFlags.None, ulong alignment = 0, HeapProperties? heapProperties = null)
    {
        var resourceDesc = D3D12ResourceDesc.Buffer(size, flags, alignment);
        return Create(device, ref resourceDesc, initialState, heapProperties);
    }

    public static unsafe D3D12RenderBuffer Create(ID3D12Device* device, ref ResourceDesc resourceDesc,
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
            var buffer = new D3D12RenderBuffer(in resource);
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
