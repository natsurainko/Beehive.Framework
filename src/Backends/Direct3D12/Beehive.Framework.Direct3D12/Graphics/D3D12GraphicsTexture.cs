using Beehive.Framework.Direct3D12.Graphics.Descriptor;
using Beehive.Framework.Direct3D12.Helpers;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Graphics;

public abstract class D3D12GraphicsTexture(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null) : D3D12GraphicsResource(in resource)
{
    public ResourceDesc ResourceDesc { get; } = resourceDesc;

    public ClearValue? ClearValue { get; } = clearValue;

    public static unsafe D3D12GraphicsTexture1D Tex1D(ID3D12Device* device, Format format, ulong width,
        ResourceStates initialState, ushort arraySize = 1, ushort mipLevels = 0,
        ResourceFlags flags = ResourceFlags.None, TextureLayout layout = TextureLayout.LayoutUnknown,
        ulong alignment = 0, HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        var resourceDesc = D3D12ResourceDesc.Tex1D(format, width, arraySize, mipLevels, flags, layout, alignment);
        return Tex1D(device, ref resourceDesc, initialState, heapProperties, clearValue);
    }

    public static unsafe D3D12GraphicsTexture1D Tex1D(ID3D12Device* device, ref ResourceDesc resourceDesc, ResourceStates initialState,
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
            var texture = new D3D12GraphicsTexture1D(in resource, resourceDesc, clearValue);
            // Transfer the COM reference to the texture before disposing the temporary.
            resource = default;
            return texture;
        }
        finally
        {
            resource.Dispose();
        }
    }
    
    public static unsafe D3D12GraphicsTexture2D Tex2D(ID3D12Device* device, Format format, ulong width, uint height,
        ResourceStates initialState, ushort arraySize = 1, ushort mipLevels = 0,
        uint sampleCount = 1, uint sampleQuality = 0, ResourceFlags flags = ResourceFlags.None,
        TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        var resourceDesc = D3D12ResourceDesc.Tex2D(format, width, height, arraySize, mipLevels,
            sampleCount, sampleQuality, flags, layout, alignment);
        return Tex2D(device, ref resourceDesc, initialState, heapProperties, clearValue);
    }

    public static unsafe D3D12GraphicsTexture2D Tex2D(ID3D12Device* device, ref ResourceDesc resourceDesc, ResourceStates initialState,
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
            var texture = new D3D12GraphicsTexture2D(in resource, resourceDesc, clearValue);
            // Transfer the COM reference to the texture before disposing the temporary.
            resource = default;
            return texture;
        }
        finally
        {
            resource.Dispose();
        }
    }
    
    public static unsafe D3D12GraphicsTexture3D Tex3D(ID3D12Device* device, Format format, ulong width, uint height,
        ushort depth, ResourceStates initialState, ushort mipLevels = 0, ResourceFlags flags = ResourceFlags.None,
        TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0,
        HeapProperties? heapProperties = null, ClearValue? clearValue = null)
    {
        var resourceDesc = D3D12ResourceDesc.Tex3D(format, width, height, depth, mipLevels, flags, layout, alignment);
        return Tex3D(device, ref resourceDesc, initialState, heapProperties, clearValue);
    }

    public static unsafe D3D12GraphicsTexture3D Tex3D(ID3D12Device* device, ref ResourceDesc resourceDesc, ResourceStates initialState,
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
            var texture = new D3D12GraphicsTexture3D(in resource, resourceDesc, clearValue);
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

public sealed class D3D12GraphicsTexture1D(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null)
    : D3D12GraphicsTexture(in resource, in resourceDesc, clearValue);

public sealed class D3D12GraphicsTexture2D(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null)
    : D3D12GraphicsTexture(in resource, in resourceDesc, clearValue)
{
    private uint MipLevels => ResourceDesc.MipLevels == 0 ? 1u : ResourceDesc.MipLevels;

    public unsafe void CreateShaderResourceView(ID3D12Device* device, CpuDescriptorHandle handle)
    {
        ShaderResourceViewDesc desc = new()
        {
            Format = ResourceDesc.Format.GetShaderResourceFormat(),
            ViewDimension = SrvDimension.Texture2D,
            Shader4ComponentMapping = D3D12DescriptorHeap.DefaultShader4ComponentMapping
        };

        if (ResourceDesc.DepthOrArraySize > 1)
        {
            desc.ViewDimension = SrvDimension.Texture2Darray;
            desc.Anonymous.Texture2DArray.MostDetailedMip = 0;
            desc.Anonymous.Texture2DArray.MipLevels = MipLevels;
            desc.Anonymous.Texture2DArray.FirstArraySlice = 0;
            desc.Anonymous.Texture2DArray.ArraySize = ResourceDesc.DepthOrArraySize;
        }
        else
        {
            desc.Anonymous.Texture2D.MostDetailedMip = 0;
            desc.Anonymous.Texture2D.MipLevels = MipLevels;
        }

        device->CreateShaderResourceView(GetResource(), ref desc, handle);
    }

    public unsafe void CreateUnorderedAccessView(ID3D12Device* device, CpuDescriptorHandle handle)
    {
        UnorderedAccessViewDesc desc = new()
        {
            Format = ResourceDesc.Format.GetShaderResourceFormat(),
            ViewDimension = UavDimension.Texture2D
        };

        if (ResourceDesc.DepthOrArraySize > 1)
        {
            desc.ViewDimension = UavDimension.Texture2Darray;
            desc.Anonymous.Texture2DArray.MipSlice = 0;
            desc.Anonymous.Texture2DArray.FirstArraySlice = 0;
            desc.Anonymous.Texture2DArray.ArraySize = ResourceDesc.DepthOrArraySize;
        }
        else
        {
            desc.Anonymous.Texture2D.MipSlice = 0;
        }

        device->CreateUnorderedAccessView(GetResource(), null, ref desc, handle);
    }
}

public sealed class D3D12GraphicsTexture3D(
    in ComPtr<ID3D12Resource> resource,
    in ResourceDesc resourceDesc,
    ClearValue? clearValue = null)
    : D3D12GraphicsTexture(in resource, in resourceDesc, clearValue);

/// <summary>
/// Creation parameters of a texture derived from its declared format and the
/// usage collected across a render pipeline.
/// </summary>
/// <remarks>
/// A depth texture that is also read as a shader resource must be created with a
/// typeless format; the depth-stencil and shader-resource views then use concrete
/// formats. All other textures keep their declared format.
/// </remarks>
public readonly struct D3D12GraphicsTextureDescription
{
    /// <summary>Format the texture resource is created with.</summary>
    public Format ResourceFormat { get; }

    /// <summary>Format used to create a shader-resource view.</summary>
    public Format ShaderResourceFormat { get; }

    /// <summary>Format used to create a render-target view.</summary>
    public Format RenderTargetFormat { get; }

    /// <summary>Format used to create a depth-stencil view.</summary>
    public Format DepthStencilFormat { get; }

    /// <summary>Format of the clear value recorded at resource creation.</summary>
    public Format ClearFormat { get; }

    public ResourceFlags Flags { get; }

    private D3D12GraphicsTextureDescription(
        Format resourceFormat,
        Format shaderResourceFormat,
        Format renderTargetFormat,
        Format depthStencilFormat,
        Format clearFormat,
        ResourceFlags flags)
    {
        ResourceFormat = resourceFormat;
        ShaderResourceFormat = shaderResourceFormat;
        RenderTargetFormat = renderTargetFormat;
        DepthStencilFormat = depthStencilFormat;
        ClearFormat = clearFormat;
        Flags = flags;
    }

    public static D3D12GraphicsTextureDescription Create(
        Format declaredFormat,
        D3D12GraphicsResourceUsage usage)
    {
        bool isDepthFormat = declaredFormat.IsDepthFormat();
        bool isShaderResource = (usage & D3D12GraphicsResourceUsage.ShaderResource) != 0;
        bool isUnorderedAccess = (usage & D3D12GraphicsResourceUsage.UnorderedAccess) != 0;
        bool isRenderTarget = (usage & D3D12GraphicsResourceUsage.RenderTarget) != 0;
        bool isDepthStencil = (usage & D3D12GraphicsResourceUsage.DepthStencil) != 0;

        if (isDepthFormat && isUnorderedAccess)
            throw new InvalidOperationException(
                $"Depth format '{declaredFormat}' cannot be used as an unordered access resource.");

        if (isDepthFormat && isRenderTarget)
            throw new InvalidOperationException(
                $"Depth format '{declaredFormat}' cannot be used as a render target.");

        if (!isDepthFormat && isDepthStencil)
            throw new InvalidOperationException(
                $"Format '{declaredFormat}' cannot be used as a depth-stencil resource.");

        ResourceFlags flags = ResourceFlags.None;
        if (isRenderTarget || (usage & D3D12GraphicsResourceUsage.Present) != 0)
            flags |= ResourceFlags.AllowRenderTarget;
        if (isDepthStencil)
            flags |= ResourceFlags.AllowDepthStencil;
        if (isUnorderedAccess)
            flags |= ResourceFlags.AllowUnorderedAccess;

        // A depth texture read as a shader resource needs a typeless resource format
        // so that depth-stencil and shader-resource views can use different formats.
        Format resourceFormat = isDepthFormat && isShaderResource
            ? declaredFormat.GetTypelessFormat()
            : declaredFormat;

        return new D3D12GraphicsTextureDescription(
            resourceFormat,
            isDepthFormat ? declaredFormat.GetShaderResourceFormat() : declaredFormat,
            declaredFormat,
            isDepthFormat ? declaredFormat.GetDepthStencilFormat() : declaredFormat,
            declaredFormat,
            flags);
    }
}

/// <summary>Format conversions used when creating views over typed or typeless textures.</summary>
public static class D3D12GraphicsFormatExtensions
{
    /// <summary>Whether the format is a depth or depth-stencil format.</summary>
    public static bool IsDepthFormat(this Format format) =>
        format is Format.FormatD32Float or Format.FormatD24UnormS8Uint or Format.FormatD16Unorm;

    /// <summary>The typeless equivalent of a depth format.</summary>
    public static Format GetTypelessFormat(this Format format) => format switch
    {
        Format.FormatD32Float => Format.FormatR32Typeless,
        Format.FormatD24UnormS8Uint => Format.FormatR24G8Typeless,
        Format.FormatD16Unorm => Format.FormatR16Typeless,
        _ => format
    };

    /// <summary>The non-depth format used to read a depth texture as a shader resource.</summary>
    public static Format GetShaderResourceFormat(this Format format) => format switch
    {
        Format.FormatD32Float or Format.FormatR32Typeless => Format.FormatR32Float,
        Format.FormatD24UnormS8Uint or Format.FormatR24G8Typeless => Format.FormatR24UnormX8Typeless,
        Format.FormatD16Unorm or Format.FormatR16Typeless => Format.FormatR16Unorm,
        _ => format
    };

    /// <summary>The depth-stencil format used to create a depth-stencil view.</summary>
    public static Format GetDepthStencilFormat(this Format format) => format switch
    {
        Format.FormatD32Float or Format.FormatR32Typeless => Format.FormatD32Float,
        Format.FormatD24UnormS8Uint or Format.FormatR24G8Typeless => Format.FormatD24UnormS8Uint,
        Format.FormatD16Unorm or Format.FormatR16Typeless => Format.FormatD16Unorm,
        _ => throw new InvalidOperationException($"Format '{format}' is not a depth-stencil format.")
    };
}
