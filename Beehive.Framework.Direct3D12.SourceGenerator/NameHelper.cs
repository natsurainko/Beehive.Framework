using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Direct3D12.SourceGenerator;

public static class NameHelper
{
    public static string GetPipelineProviderType(RenderPipelineModel model)
        => $"{model.Class.GetQualifiedTypeName()}.D3D12Provider";

    public static string GetConstantBufferType(ConstantBufferParameterModel constantBufferModel)
        => GetConstantBufferType(constantBufferModel.Class);

    public static string GetStructuredBufferType(StructuredBufferParameterModel structuredBufferModel)
        => GetStructuredBufferType(structuredBufferModel.Class);

    public static string GetConstantBufferType(ConstantBufferResourceModel constantBufferModel)
        => GetConstantBufferType(constantBufferModel.Class);

    public static string GetStructuredBufferType(StructuredBufferResourceModel structuredBufferModel)
        => GetStructuredBufferType(structuredBufferModel.Class);

    public static string GetRWStructuredBufferType(RWStructuredBufferParameterModel rwStructuredBufferModel)
        => GetRWStructuredBufferType(rwStructuredBufferModel.Class);

    public static string GetRWStructuredBufferType(RWStructuredBufferResourceModel rwStructuredBufferModel)
        => GetRWStructuredBufferType(rwStructuredBufferModel.Class);

    private static string GetConstantBufferType(string className)
    {
        string typeFullName = className.GetQualifiedTypeName();
        return $"D3D12ConstantBuffer<{typeFullName}.D3D12.ConstantBufferWrapper, {typeFullName}.Layout>";
    }

    private static string GetStructuredBufferType(string className)
    {
        string typeFullName = className.GetQualifiedTypeName();
        return $"D3D12StructuredBuffer<{typeFullName}.D3D12.StructuredBufferWrapper, {typeFullName}.Layout>";
    }

    private static string GetRWStructuredBufferType(string className)
    {
        string typeFullName = className.GetQualifiedTypeName();
        return $"D3D12RWStructuredBuffer<{typeFullName}.Layout>";
    }
    
    public static string GetD3D12TextureFormat(TextureFormatModel format) => format switch
    {
        TextureFormatModel.R8G8B8A8_UNorm => "global::Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm",
        TextureFormatModel.R16G16B16A16_Float => "global::Silk.NET.DXGI.Format.FormatR16G16B16A16Float",
        TextureFormatModel.R32G32B32A32_Float => "global::Silk.NET.DXGI.Format.FormatR32G32B32A32Float",
        TextureFormatModel.R8_UNorm => "global::Silk.NET.DXGI.Format.FormatR8Unorm",
        TextureFormatModel.R16_Float => "global::Silk.NET.DXGI.Format.FormatR16Float",
        TextureFormatModel.R32_Float => "global::Silk.NET.DXGI.Format.FormatR32Float",
        TextureFormatModel.D32_Float => "global::Silk.NET.DXGI.Format.FormatD32Float",
        TextureFormatModel.D24_UNorm_S8_UInt => "global::Silk.NET.DXGI.Format.FormatD24UnormS8Uint",
        _ => throw new ArgumentOutOfRangeException()
    };
    
    public static string GetD3D12InputElementFormat(string type) => type switch
    {
        "float" => "global::Silk.NET.DXGI.Format.FormatR32Float",
        "float2" => "global::Silk.NET.DXGI.Format.FormatR32G32Float",
        "float3" => "global::Silk.NET.DXGI.Format.FormatR32G32B32Float",
        "float4" => "global::Silk.NET.DXGI.Format.FormatR32G32B32A32Float",
        _ => throw new ArgumentOutOfRangeException()
    };

    public static string GetD3D12DescriptorRangeType(ShaderBindingType bindingType) => bindingType switch
    {
        ShaderBindingType.ConstantBuffer => "DescriptorRangeType.Cbv",
        ShaderBindingType.ShaderResource => "DescriptorRangeType.Srv",
        ShaderBindingType.UnorderedAccess => "DescriptorRangeType.Uav",
        _ => throw new ArgumentOutOfRangeException()
    };

    public static string GetD3D12RootParameterType(ShaderBindingType bindingType) => bindingType switch
    {
        ShaderBindingType.ConstantBuffer => "RootParameterType.TypeCbv",
        ShaderBindingType.ShaderResource => "RootParameterType.TypeSrv",
        ShaderBindingType.UnorderedAccess => "RootParameterType.TypeUav",
        _ => throw new ArgumentOutOfRangeException()
    };
    
    public static string GetIdentifier(this ResourceReference reference) => reference.IsResource ? reference.Name.ToFieldName() : reference.Name;
    
    public static string? GetD3D12Type(this ResourceReference reference) => reference.Kind switch
    {
        ResourceKind.Texture2D or ResourceKind.Texture2DArray => "D3D12GraphicsTexture2D",
        ResourceKind.ConstantBuffer when reference.As<ConstantBufferParameterModel>() is { } constantBuffer
            => GetConstantBufferType(constantBuffer),
        ResourceKind.ConstantBuffer when reference.As<ConstantBufferResourceModel>() is { } constantBufferResource
            => GetConstantBufferType(constantBufferResource),
        ResourceKind.StructuredBuffer when reference.As<StructuredBufferParameterModel>() is { } structuredBuffer
            => GetStructuredBufferType(structuredBuffer),
        ResourceKind.StructuredBuffer when reference.As<StructuredBufferResourceModel>() is { } structuredBufferResource
            => GetStructuredBufferType(structuredBufferResource),
        ResourceKind.RWStructuredBuffer when reference.As<RWStructuredBufferParameterModel>() is { } rwStructuredBuffer
            => GetRWStructuredBufferType(rwStructuredBuffer),
        ResourceKind.RWStructuredBuffer when reference.As<RWStructuredBufferResourceModel>() is { } rwStructuredBufferResource
            => GetRWStructuredBufferType(rwStructuredBufferResource),
        _ => null
    };
}
