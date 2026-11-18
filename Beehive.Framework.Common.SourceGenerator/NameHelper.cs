using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Common.SourceGenerator;

public static class NameHelper
{
    public static string GetConstantBufferType(RenderPassModel.ConstantBufferParameterModel constantBufferModel)
        => $"IConstantBuffer<{constantBufferModel.Class.GetQualifiedName()}>";

    public static string GetStructuredBufferType(RenderPassModel.StructuredBufferParameterModel structuredBufferModel)
        => $"IStructuredBuffer<{structuredBufferModel.Class.GetQualifiedName()}>";
    
    public static string GetBufferLayoutFieldType(BufferLayoutModel.BufferFieldModel field)
    {
        return field.Type switch
        {
            FieldTypeKind.Float => "float",
            FieldTypeKind.Vector2 => "Vector2",
            FieldTypeKind.Vector3 => "Vector3",
            FieldTypeKind.Vector4 => "Vector4",
            FieldTypeKind.Matrix4x4 => "Matrix4x4",
            _ => $"global::{field.LayoutTypeName}.Layout"
        };
    }
}
