using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Graph;

public static class RenderPipelineGraphBuilder
{
    public static RenderPipelineGraph Build(
        RenderPipelineModel pipeline,
        ImmutableDictionary<string, RenderPassModel> definitions)
    {
        var nodes = new Dictionary<string, RenderPassNode>(StringComparer.Ordinal);

        foreach (var pass in pipeline.Passes.RenderPasses)
            nodes[pass.Id] = new RenderPassNode { Pass = pass };

        var edges = ImmutableArray.CreateBuilder<RenderPassEdge>();

        foreach (var node in nodes.Values)
        {
            foreach (var dependency in node.Pass.Dependencies.PassDependencies)
                AddEdge(dependency.Pass, node);

            foreach (var binding in node.Pass.Bindings.ResourceBindings)
            {
                if (binding.Resource is not null ||
                    binding.SourcePass is null ||
                    binding.Output is null)
                    continue;

                AddEdge(binding.SourcePass, node);
            }
        }

        var (passResourceUsages, pipelineResourceUsages) = AnalyzeResourceUsages(pipeline, definitions, nodes);

        return new RenderPipelineGraph
        {
            Pipeline = pipeline,
            Nodes = nodes.ToImmutableDictionary(StringComparer.Ordinal),
            Edges = edges.ToImmutable(),
            PassResourceUsages = passResourceUsages,
            PipelineResourceUsages = pipelineResourceUsages
        };

        // References are validated by the analyzers; skip invalid edges defensively.
        void AddEdge(string sourceId, RenderPassNode target)
        {
            if (!nodes.TryGetValue(sourceId, out var source)) return;

            edges.Add(new RenderPassEdge
            {
                Source = source,
                Target = target
            });
        }
    }

    /// <summary>
    /// Collects, for every pass instance, the usage of the resources the pass creates, and
    /// for every pipeline resource, the usage contributed by the passes that bind it.
    /// Usage contributed by downstream passes that consume a pass output is propagated
    /// back to the creating pass or pipeline resource.
    /// </summary>
    private static (
        ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>> PassResourceUsages,
        ImmutableDictionary<string, ResourceUsageFlags> PipelineResourceUsages) AnalyzeResourceUsages(
        RenderPipelineModel pipeline,
        ImmutableDictionary<string, RenderPassModel> definitions,
        Dictionary<string, RenderPassNode> nodes)
    {
        Dictionary<string, Dictionary<string, ResourceUsageFlags>> usages = new(StringComparer.Ordinal);
        Dictionary<string, ResourceUsageFlags> pipelineUsages = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyDictionary<string, ResourceReference>> lookups = new(StringComparer.Ordinal);

        // 1. Usage declared by the pass definitions themselves.
        foreach (var node in nodes.Values)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            var lookup = ResourceReference.BuildLookup(definition);
            lookups[node.Id] = lookup;

            var declarationUsages = new Dictionary<string, ResourceUsageFlags>(StringComparer.Ordinal);
            usages[node.Id] = declarationUsages;

            // Seed every local texture so consumers can index the map unconditionally.
            foreach (var resource in definition.Resources.Items)
            {
                if (resource is Texture2DResourceModel or Texture2DArrayResourceModel)
                    declarationUsages[resource.Id] = ResourceUsageFlags.None;
            }

            foreach (var target in definition.Targets.Items)
            {
                if (!lookup.TryGetValue(target.Resource, out var reference)) continue;

                Add(declarationUsages, reference.Name, target is ColorTargetModel
                    ? ResourceUsageFlags.RenderTarget
                    : ResourceUsageFlags.DepthStencil);
            }

            foreach (var stage in definition.Shaders.Items)
            {
                if (stage.Bindings is null) continue;

                foreach (var binding in stage.Bindings.Items)
                {
                    ResourceUsageFlags usage = GetUsage(binding.BindingType);
                    if (usage == ResourceUsageFlags.None) continue;
                    if (!lookup.TryGetValue(binding.Resource, out var reference)) continue;

                    Add(declarationUsages, reference.Name, usage);
                }
            }
        }

        // 2. Usage contributed by pipeline bindings of downstream passes.
        foreach (var node in nodes.Values)
        {
            if (!usages.TryGetValue(node.Id, out var declarationUsages)) continue;

            foreach (var binding in node.Pass.Bindings.ResourceBindings)
            {
                if (binding is not { SourcePass: { } sourcePass, Output: { } output }) continue;
                if (!declarationUsages.TryGetValue(binding.Name, out var usage) || usage == ResourceUsageFlags.None) continue;

                Propagate(sourcePass, output, usage, nodes, definitions, lookups, usages, pipelineUsages, []);
            }
        }

        // 3. Usage of pipeline resources through the bindings of the passes.
        foreach (var node in nodes.Values)
        {
            if (!usages.TryGetValue(node.Id, out var declarationUsages)) continue;

            foreach (var binding in node.Pass.Bindings.ResourceBindings)
            {
                if (binding.Resource is not { } resourceId) continue;
                if (!declarationUsages.TryGetValue(binding.Name, out var usage)) continue;

                Add(pipelineUsages, resourceId, usage);
            }
        }

        // 4. The presented resource must allow render-target views.
        if (pipeline.Present?.Resource is { } presentResource)
            Add(pipelineUsages, presentResource, ResourceUsageFlags.Present);

        return (usages.ToImmutableDictionary(
                pair => pair.Key,
                pair => pair.Value.ToImmutableDictionary(StringComparer.Ordinal),
                StringComparer.Ordinal),
            pipelineUsages.ToImmutableDictionary(StringComparer.Ordinal));
    }

    private static void Propagate(
        string passId,
        string outputName,
        ResourceUsageFlags usage,
        Dictionary<string, RenderPassNode> nodes,
        ImmutableDictionary<string, RenderPassModel> definitions,
        Dictionary<string, IReadOnlyDictionary<string, ResourceReference>> lookups,
        Dictionary<string, Dictionary<string, ResourceUsageFlags>> usages,
        Dictionary<string, ResourceUsageFlags> pipelineUsages,
        HashSet<string> visited)
    {
        if (!visited.Add($"{passId}/{outputName}")) return;
        if (!definitions.TryGetValue(passId, out var definition)) return;

        var output = definition.Outputs.Items.FirstOrDefault(item => item.Name == outputName);
        if (output is null || !lookups[passId].TryGetValue(output.Resource, out var reference)) return;

        if (reference.IsResource)
        {
            // Only textures are created from usage-dependent parameters.
            if (reference.Kind is ResourceKind.Texture2D or ResourceKind.Texture2DArray)
                Add(usages[passId], reference.Name, usage);

            return;
        }

        // The output forwards a parameter; follow how the source pass binds that parameter.
        if (!nodes.TryGetValue(passId, out var node)) return;

        var parameterBinding = node.Pass.Bindings.ResourceBindings.FirstOrDefault(item => item.Name == reference.Name);

        if (parameterBinding is { Resource: { } pipelineResource })
        {
            Add(pipelineUsages, pipelineResource, usage);
            return;
        }

        if (parameterBinding is not { SourcePass: { } sourcePass, Output: { } sourceOutput }) return;

        Propagate(sourcePass, sourceOutput, usage, nodes, definitions, lookups, usages, pipelineUsages, visited);
    }

    private static void Add(Dictionary<string, ResourceUsageFlags> usages, string name, ResourceUsageFlags usage)
    {
        usages[name] = usages.TryGetValue(name, out var existing) ? existing | usage : usage;
    }

    private static ResourceUsageFlags GetUsage(ShaderBindingType bindingType) => bindingType switch
    {
        ShaderBindingType.ShaderResource => ResourceUsageFlags.ShaderResource,
        ShaderBindingType.UnorderedAccess => ResourceUsageFlags.UnorderedAccess,
        _ => ResourceUsageFlags.None
    };
}
