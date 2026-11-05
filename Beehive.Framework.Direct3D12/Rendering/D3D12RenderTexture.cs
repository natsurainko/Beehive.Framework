using Beehive.Framework.Direct3D12.Helpers;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Rendering;

public abstract class D3D12RenderTexture(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null) : D3D12RenderResource(RenderResourceKind.Texture, in resource)
{
    public ResourceDesc ResourceDesc { get; } = resourceDesc;

    public ClearValue? ClearValue { get; } = clearValue;

    public static unsafe D3D12RenderTexture1D Tex1D(ID3D12Device* device, Format format, ulong width,
        ResourceStates initialState, ushort arraySize = 1, ushort mipLevels = 0,
        ResourceFlags flags = ResourceFlags.None, TextureLayout layout = TextureLayout.LayoutUnknown,
        ulong alignment = 0, HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        var resourceDesc = D3D12ResourceDesc.Tex1D(format, width, arraySize, mipLevels, flags, layout, alignment);
        return Tex1D(device, ref resourceDesc, initialState, heapProperties, clearValue);
    }

    public static unsafe D3D12RenderTexture1D Tex1D(ID3D12Device* device, ref ResourceDesc resourceDesc, ResourceStates initialState,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        resourceDesc.Dimension = ResourceDimension.Texture1D;
        ClearValue clearValueStruct = clearValue ?? default;
        ClearValue* clearValuePtr = clearValue == null ? null : &clearValueStruct;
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
                    clearValuePtr,
                    out resource
                )
            );
            var texture = new D3D12RenderTexture1D(in resource, resourceDesc, clearValue);
            // Transfer the COM reference to the texture before disposing the temporary.
            resource = default;
            return texture;
        }
        finally
        {
            resource.Dispose();
        }
    }
    
    public static unsafe D3D12RenderTexture2D Tex2D(ID3D12Device* device, Format format, ulong width, uint height,
        ResourceStates initialState, ushort arraySize = 1, ushort mipLevels = 0,
        uint sampleCount = 1, uint sampleQuality = 0, ResourceFlags flags = ResourceFlags.None,
        TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        var resourceDesc = D3D12ResourceDesc.Tex2D(format, width, height, arraySize, mipLevels,
            sampleCount, sampleQuality, flags, layout, alignment);
        return Tex2D(device, ref resourceDesc, initialState, heapProperties, clearValue);
    }

    public static unsafe D3D12RenderTexture2D Tex2D(ID3D12Device* device, ref ResourceDesc resourceDesc, ResourceStates initialState,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        resourceDesc.Dimension = ResourceDimension.Texture2D;
        ClearValue clearValueStruct = clearValue ?? default;
        ClearValue* clearValuePtr = clearValue == null ? null : &clearValueStruct;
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
                    clearValuePtr,
                    out resource
                )
            );
            var texture = new D3D12RenderTexture2D(in resource, resourceDesc, clearValue);
            // Transfer the COM reference to the texture before disposing the temporary.
            resource = default;
            return texture;
        }
        finally
        {
            resource.Dispose();
        }
    }
    
    public static unsafe D3D12RenderTexture3D Tex3D(ID3D12Device* device, Format format, ulong width, uint height,
        ushort depth, ResourceStates initialState, ushort mipLevels = 0, ResourceFlags flags = ResourceFlags.None,
        TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        var resourceDesc = D3D12ResourceDesc.Tex3D(format, width, height, depth, mipLevels, flags, layout, alignment);
        return Tex3D(device, ref resourceDesc, initialState, heapProperties, clearValue);
    }

    public static unsafe D3D12RenderTexture3D Tex3D(ID3D12Device* device, ref ResourceDesc resourceDesc, ResourceStates initialState,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        resourceDesc.Dimension = ResourceDimension.Texture3D;
        ClearValue clearValueStruct = clearValue ?? default;
        ClearValue* clearValuePtr = clearValue == null ? null : &clearValueStruct;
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
                    clearValuePtr,
                    out resource
                )
            );
            var texture = new D3D12RenderTexture3D(in resource, resourceDesc, clearValue);
            // Transfer the COM reference to the texture before disposing the temporary.
            resource = default;
            return texture;
        }
        finally
        {
            resource.Dispose();
        }
    }
}

public sealed class D3D12RenderTexture1D(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null)
    : D3D12RenderTexture(in resource, in resourceDesc, clearValue);

public sealed class D3D12RenderTexture2D(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null)
    : D3D12RenderTexture(in resource, in resourceDesc, clearValue);

public sealed class D3D12RenderTexture3D(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null)
    : D3D12RenderTexture(in resource, in resourceDesc, clearValue);
