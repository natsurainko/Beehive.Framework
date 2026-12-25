using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Common.SourceGenerator;

public static class NameHelper
{
    public static string GetConstantBufferType(ConstantBufferParameterModel constantBufferModel)
        => $"IConstantBuffer<{constantBufferModel.Class.GetQualifiedTypeName()}>";

    public static string GetStructuredBufferType(StructuredBufferParameterModel structuredBufferModel)
        => $"IStructuredBuffer<{structuredBufferModel.Class.GetQualifiedTypeName()}>";
    
    public static string GetConstantBufferType(ConstantBufferResourceModel constantBufferModel)
        => $"IConstantBuffer<{constantBufferModel.Class.GetQualifiedTypeName()}>";

    public static string GetStructuredBufferType(StructuredBufferResourceModel structuredBufferModel)
        => $"IStructuredBuffer<{structuredBufferModel.Class.GetQualifiedTypeName()}>";
    
    public static string GetBufferLayoutFieldType(BufferLayoutModel.BufferFieldModel field)
    {
        return field.Type switch
        {
            "float" => "float",
            "float2" => "Vector2",
            "float3" => "Vector3",
            "float4" => "Vector4",
            "matrix4x4" => "Matrix4x4",
            _ => $"global::{field.LayoutTypeName}.Layout"
        };
    }
}
