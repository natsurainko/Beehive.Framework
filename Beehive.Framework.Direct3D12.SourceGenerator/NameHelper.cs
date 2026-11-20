using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Direct3D12.SourceGenerator;

public static class NameHelper
{
    public static string GetPipelineProviderType(RenderPipelineModel model)
    {
        string typeFullName = model.Class.GetQualifiedName();
        return $"{typeFullName}.D3D12Provider";
    }
    
    public static string GetConstantBufferType(RenderPassModel.ConstantBufferParameterModel constantBufferModel)
    {
        string typeFullName = constantBufferModel.Class.GetQualifiedName();
        return $"D3D12ConstantBuffer<{typeFullName}.D3D12.ConstantBufferWrapper, {typeFullName}.Layout>";
    }
    
    public static string GetStructuredBufferType(RenderPassModel.StructuredBufferParameterModel structuredBufferModel)
    {
        string typeFullName = structuredBufferModel.Class.GetQualifiedName();
        return $"D3D12StructuredBuffer<{typeFullName}.D3D12.StructuredBufferWrapper, {typeFullName}.Layout>";
    }
    
    public static string GetConstantBufferType(ConstantBufferModel constantBufferModel)
    {
        string typeFullName = constantBufferModel.Class.GetQualifiedName();
        return $"D3D12ConstantBuffer<{typeFullName}.D3D12.ConstantBufferWrapper, {typeFullName}.Layout>";
    }
    
    public static string GetStructuredBufferType(StructuredBufferModel structuredBufferModel)
    {
        string typeFullName = structuredBufferModel.Class.GetQualifiedName();
        return $"D3D12StructuredBuffer<{typeFullName}.D3D12.StructuredBufferWrapper, {typeFullName}.Layout>";
    }
}
