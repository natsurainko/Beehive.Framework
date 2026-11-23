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
}
