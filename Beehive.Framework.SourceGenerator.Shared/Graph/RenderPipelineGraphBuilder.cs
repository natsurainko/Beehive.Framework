using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Graph;

public static class RenderPipelineGraphBuilder
{
    public static RenderPipelineGraph Build(RenderPipelineModel pipeline)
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

        return new RenderPipelineGraph
        {
            Pipeline = pipeline,
            Nodes = nodes.ToImmutableDictionary(StringComparer.Ordinal),
            Edges = edges.ToImmutable()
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
}
