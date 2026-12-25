using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.OpenGL.SourceGenerator;

public static class NameHelper
{
    public static string GetConstantBufferType(ConstantBufferParameterModel constantBufferModel)
        => GetConstantBufferType(constantBufferModel.Class);

    public static string GetConstantBufferType(ConstantBufferResourceModel constantBufferModel)
        => GetConstantBufferType(constantBufferModel.Class);

    public static string GetStructuredBufferType(StructuredBufferParameterModel structuredBufferModel)
        => GetStructuredBufferType(structuredBufferModel.Class);

    public static string GetStructuredBufferType(StructuredBufferResourceModel structuredBufferModel)
        => GetStructuredBufferType(structuredBufferModel.Class);

    public static string GetRWStructuredBufferType(RWStructuredBufferParameterModel rwStructuredBufferModel)
        => GetRWStructuredBufferType(rwStructuredBufferModel.Class);

    public static string GetRWStructuredBufferType(RWStructuredBufferResourceModel rwStructuredBufferModel)
        => GetRWStructuredBufferType(rwStructuredBufferModel.Class);

    private static string GetConstantBufferType(string className)
    {
        string typeFullName = className.GetQualifiedTypeName();
        return $"GLConstantBuffer<{typeFullName}.GL.ConstantBufferWrapper, {typeFullName}.Layout>";
    }

    private static string GetStructuredBufferType(string className)
    {
        string typeFullName = className.GetQualifiedTypeName();
        return $"GLStructuredBuffer<{typeFullName}.GL.StructuredBufferWrapper, {typeFullName}.Layout>";
    }

    private static string GetRWStructuredBufferType(string className)
    {
        return $"GLRWStructuredBuffer<{className.GetQualifiedTypeName()}.Layout>";
    }

    public static string GetIdentifier(this ResourceReference reference) =>
        reference.IsResource ? reference.Name.ToFieldName() : reference.Name;

    public static string? GetGLType(this ResourceReference reference) => reference.Kind switch
    {
        ResourceKind.Texture2D or ResourceKind.Texture2DArray => "GLTexture2D",
        ResourceKind.ConstantBuffer when reference.As<ConstantBufferParameterModel>() is { } parameter
            => GetConstantBufferType(parameter),
        ResourceKind.ConstantBuffer when reference.As<ConstantBufferResourceModel>() is { } resource
            => GetConstantBufferType(resource),
        ResourceKind.StructuredBuffer when reference.As<StructuredBufferParameterModel>() is { } parameter
            => GetStructuredBufferType(parameter),
        ResourceKind.StructuredBuffer when reference.As<StructuredBufferResourceModel>() is { } resource
            => GetStructuredBufferType(resource),
        ResourceKind.RWStructuredBuffer when reference.As<RWStructuredBufferParameterModel>() is { } parameter
            => GetRWStructuredBufferType(parameter),
        ResourceKind.RWStructuredBuffer when reference.As<RWStructuredBufferResourceModel>() is { } resource
            => GetRWStructuredBufferType(resource),
        _ => null
    };
}
