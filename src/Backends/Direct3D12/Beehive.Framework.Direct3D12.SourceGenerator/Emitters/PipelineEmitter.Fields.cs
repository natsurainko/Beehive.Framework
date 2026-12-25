using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PipelineEmitter
{
    private static IEnumerable<IGenerationNode> Fields(PipelineEmitterContext context)
    {
        if (!context.ShouldGenerateMembers) yield break;
        
        foreach (var node in UserPipelineField(context)) yield return node;
        foreach (var node in RenderPassFields(context)) yield return node;
        foreach (var node in ResourceUsageFields(context)) yield return node;
        foreach (var node in PassBarrierFields(context)) yield return node;
        foreach (var node in ResourceFields(context)) yield return node;
    }

    // 0. User Pipeline Field
    private static IEnumerable<IGenerationNode> UserPipelineField(PipelineEmitterContext context)
    {
        string userPipelineType = context.Class.GetQualifiedName();
        
        yield return FieldExpressionNode("_userPipeline", userPipelineType,
            expression: $"ActivatorUtilities.CreateInstance<{userPipelineType}>(serviceProvider)",
            keywords: ["private", "readonly"]);
        
        yield return SpanLineNode();
    }

    // 1. Declared Render Passes
    private static IEnumerable<IGenerationNode> RenderPassFields(PipelineEmitterContext context)
    {
        foreach (var node in context.SortedNodes)
        {
            string fieldType = $"{context.Definitions[node.Id].Class.GetQualifiedTypeName()}.D3D12";

            yield return FieldExpressionNode(node.Id.ToFieldName(), fieldType,
                expression: $"ActivatorUtilities.CreateInstance<{fieldType}>(serviceProvider)",
                keywords: ["private", "readonly"]);
        }

        yield return SpanLineNode();
    }

    // 2. Resource usages of each pass instance, consumed when the pass creates its resources.
    private static IEnumerable<IGenerationNode> ResourceUsageFields(PipelineEmitterContext context)
    {
        foreach (var node in context.SortedNodes)
        {
            var usages = context.PassResourceUsages.TryGetValue(node.Id, out var passUsages)
                ? passUsages
                : ImmutableDictionary<string, ResourceUsageFlags>.Empty;

            string entries = string.Join(", ",
                context.Definitions[node.Id].Resources.Items
                    .Where(resource => resource is Texture2DResourceModel or Texture2DArrayResourceModel)
                    .Select(resource =>
                    {
                        ResourceUsageFlags usage = usages.TryGetValue(resource.Id, out var value)
                            ? value
                            : ResourceUsageFlags.None;
                        return $"[\"{resource.Id}\"] = {FormatUsage(usage)}";
                    }));

            string expression = entries.Length == 0
                ? "new Dictionary<string, D3D12GraphicsResourceUsage>()"
                : $"new Dictionary<string, D3D12GraphicsResourceUsage> {{ {entries} }}";

            yield return FieldExpressionNode($"{node.Id.ToFieldName()}ResourceUsages",
                "IReadOnlyDictionary<string, D3D12GraphicsResourceUsage>",
                expression,
                keywords: ["private", "static", "readonly"]);

            // Creation state of each local texture, matching the state of its first use.
            var initialStates = context.PassInitialStates.TryGetValue(node.Id, out var passInitialStates)
                ? passInitialStates
                : ImmutableDictionary<string, BarrierState>.Empty;

            string stateEntries = string.Join(", ",
                context.Definitions[node.Id].Resources.Items
                    .Where(resource => resource is Texture2DResourceModel or Texture2DArrayResourceModel)
                    .Select(resource =>
                    {
                        BarrierState state = initialStates.TryGetValue(resource.Id, out var value)
                            ? value
                            : BarrierState.Common;
                        return $"[\"{resource.Id}\"] = {FormatBarrierState(state)}";
                    }));

            string stateExpression = stateEntries.Length == 0
                ? "new Dictionary<string, ResourceStates>()"
                : $"new Dictionary<string, ResourceStates> {{ {stateEntries} }}";

            yield return FieldExpressionNode($"{node.Id.ToFieldName()}ResourceInitialStates",
                "IReadOnlyDictionary<string, ResourceStates>",
                stateExpression,
                keywords: ["private", "static", "readonly"]);
        }

        yield return SpanLineNode();
    }

    // 3. Per-pass resource barriers, contiguously grouped per pass.
    private static IEnumerable<IGenerationNode> PassBarrierFields(PipelineEmitterContext context)
    {
        if (context.BarrierCount > 0)
        {
            yield return FieldNode("_passBarriers", "ResourceBarrier*", keywords: "private");
            yield return SpanLineNode();
        }
    }

    // 4. Pipeline Resources
    private static IEnumerable<IGenerationNode> ResourceFields(PipelineEmitterContext context)
    {
        foreach (var resourceModel in context.Model.Resources.Items)
        {
            // Do not generate backend fields for BackBuffer
            if (resourceModel is BackBufferResourceModel) continue;

            string fieldType = resourceModel switch
            {
                Texture2DResourceModel or Texture2DArrayResourceModel => "D3D12GraphicsTexture2D",
                ConstantBufferResourceModel constantBufferModel => GetConstantBufferType(constantBufferModel),
                StructuredBufferResourceModel structuredBufferModel => GetStructuredBufferType(structuredBufferModel),
                RWStructuredBufferResourceModel rwStructuredBufferModel => GetRWStructuredBufferType(rwStructuredBufferModel),
                _ => "object"
            };

            yield return FieldExpressionNode(resourceModel.Id.ToFieldName(), fieldType,
                expression: "null!", keywords: "private");
        }
    }

    private static string FormatUsage(ResourceUsageFlags usage)
    {
        if (usage == ResourceUsageFlags.None)
            return "D3D12GraphicsResourceUsage.None";

        List<string> parts = [];

        if ((usage & ResourceUsageFlags.ShaderResource) != 0)
            parts.Add("D3D12GraphicsResourceUsage.ShaderResource");
        if ((usage & ResourceUsageFlags.UnorderedAccess) != 0)
            parts.Add("D3D12GraphicsResourceUsage.UnorderedAccess");
        if ((usage & ResourceUsageFlags.RenderTarget) != 0)
            parts.Add("D3D12GraphicsResourceUsage.RenderTarget");
        if ((usage & ResourceUsageFlags.DepthStencil) != 0)
            parts.Add("D3D12GraphicsResourceUsage.DepthStencil");
        if ((usage & ResourceUsageFlags.Present) != 0)
            parts.Add("D3D12GraphicsResourceUsage.Present");

        return string.Join(" | ", parts);
    }
}
