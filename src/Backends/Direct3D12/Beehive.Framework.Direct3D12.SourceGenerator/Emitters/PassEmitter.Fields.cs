using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PassEmitter
{
    private static IEnumerable<IGenerationNode> Fields(PassEmitterContext context)
    {
        yield return FieldNode("_initializationStarted", "bool", keywords: "private");
        foreach (var node in ShaderResourceNameFields(context)) yield return node;
        foreach (var node in TargetHandleFields(context)) yield return node;
        foreach (var node in PipelineStateFields(context)) yield return node;
        foreach (var node in ResourceFields(context)) yield return node;
        foreach (var node in DescriptorsCountFields(context)) yield return node;
    }

    // 1. Compiled Shader Resource Constant
    private static IEnumerable<IGenerationNode> ShaderResourceNameFields(PassEmitterContext context)
    {
        foreach (var shaderModel in context.Model.Shaders.Items)
        {
            yield return FieldExpressionNode($"{shaderModel.Stage}ShaderResourceName", "string",
                expression: $"\"{context.Class.ToDisplayString()}.{shaderModel.Stage}.dxil\"",
                keywords: ["public", "const"]);
        }
        yield return SpanLineNode();
    }

    // 2. CpuDescriptorHandle[] _targetHandles for RenderTargets
    //    GpuDescriptorHandle for DescriptorTable
    private static IEnumerable<IGenerationNode> TargetHandleFields(PassEmitterContext context)
    {
        if (context.Model.Targets.Count > 0)
        {
            yield return FieldExpressionNode("_targetHandles", "CpuDescriptorHandle[]",
                expression: $"new CpuDescriptorHandle[{context.Model.Targets.Count}]",
                keywords: ["private", "readonly"]);
        }
        
        if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
        {
            yield return FieldNode("_descriptorTableHandle", "GpuDescriptorHandle", keywords: "private");
            yield return FieldNode("_descriptorTableCpuHandle", "CpuDescriptorHandle", keywords: "private");
        }

        yield return SpanLineNode();
    }

    // 3. ID3D12PipelineState & ID3D12RootSignature for SetPipelineState()
    private static IEnumerable<IGenerationNode> PipelineStateFields(PassEmitterContext context)
    {
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return FieldExpressionNode("_pipelineState", "ComPtr<ID3D12PipelineState>",
                expression: "default", keywords: "private");
            yield return FieldExpressionNode("_rootSignature", "ComPtr<ID3D12RootSignature>",
                expression: "default", keywords: "private");
        }

        yield return FieldExpressionNode("_resourceUsages", "IReadOnlyDictionary<string, D3D12GraphicsResourceUsage>",
            expression: "null!", keywords: "private");
        yield return FieldExpressionNode("_resourceInitialStates", "IReadOnlyDictionary<string, ResourceStates>",
            expression: "null!", keywords: "private");
        yield return SpanLineNode();
    }

    // 4. Resources
    private static IEnumerable<IGenerationNode> ResourceFields(PassEmitterContext context)
    {
        foreach (var reference in context.References.Values)
        {
            if (!reference.IsResource) continue;
            if (reference.Kind is ResourceKind.Texture2D or ResourceKind.Texture2DArray)
                yield return FieldExpressionNode(reference.GetIdentifier(), "D3D12GraphicsTexture2D",
                    expression: "null!", keywords: "private");
        }
        yield return SpanLineNode();
    }

    // 5. Descriptor heap counts: CbvSrvUav, Sampler, Rtv, Dsv
    private static IEnumerable<IGenerationNode> DescriptorsCountFields(PassEmitterContext context)
    {
        uint cbvSrvUavCount = 0;
        // Static samplers are declared in the root signature and do not use the sampler heap.
        const uint samplerCount = 0;
        uint rtvCount = 0;
        uint dsvCount = 0;

        if (context.Model.Type != RenderPassKindModel.Common)
        {
            cbvSrvUavCount = (uint)context.DescriptorLayout.TableParameter.TableRange.Sum(range => range.Count);
            rtvCount = (uint)context.Model.Targets.ColorTargets.Count(target => context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer);
            dsvCount = context.DepthStencilTarget is null ? 0u : 1u;
        }

        yield return FieldExpressionNode("DescriptorsCount", "Vector4D<uint>",
            expression: $"new({cbvSrvUavCount}, {samplerCount}, {rtvCount}, {dsvCount})",
            keywords: ["public", "static", "readonly"]);
    }
}
