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

    private static string GetConstantBufferType(string className)
    {
        string typeFullName = className.GetQualifiedTypeName();
        return $"GLConstantBuffer<{typeFullName}.GL.ConstantBufferWrapper, {typeFullName}.Layout>";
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
        _ => null
    };
}
