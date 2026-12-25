using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Graph;

public class RenderPipelineGraph
{
    public RenderPipelineModel Pipeline { get; set; } = null!;

    public ImmutableDictionary<string, RenderPassNode> Nodes { get; set; } = ImmutableDictionary<string, RenderPassNode>.Empty;

    public ImmutableArray<RenderPassEdge> Edges { get; set; } = ImmutableArray<RenderPassEdge>.Empty;

    /// <summary>
    /// Per pass instance: usage of the resources the pass creates itself, keyed by
    /// the resource identifier declared in the pass definition.
    /// </summary>
    public ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>> PassResourceUsages { get; set; } =
        ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>>.Empty;

    /// <summary>
    /// Usage of each pipeline resource, keyed by the resource identifier declared in
    /// the pipeline definition.
    /// </summary>
    public ImmutableDictionary<string, ResourceUsageFlags> PipelineResourceUsages { get; set; } =
        ImmutableDictionary<string, ResourceUsageFlags>.Empty;

    // Sorts every node currently in this graph without modifying the graph
    // and without reporting diagnostics. A cycle returns false and an empty result.
    public bool TryTopologicalSort(out ImmutableArray<RenderPassNode> result)
    {
        result = ImmutableArray<RenderPassNode>.Empty;

        var incomingCounts = Nodes.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var outgoingEdges = Nodes.Keys.ToDictionary(
            id => id,
            _ => new HashSet<string>(StringComparer.Ordinal),
            StringComparer.Ordinal);

        foreach (var edge in Edges)
        {
            // Several declarations may represent the same ordering constraint.
            // Count each pair only once for sorting.
            if (outgoingEdges[edge.Source.Id].Add(edge.Target.Id))
                incomingCounts[edge.Target.Id]++;
        }

        var ready = new SortedSet<string>(
            incomingCounts.Where(pair => pair.Value == 0).Select(pair => pair.Key),
            StringComparer.Ordinal);

        var sorted = ImmutableArray.CreateBuilder<RenderPassNode>(Nodes.Count);

        while (ready.Count > 0)
        {
            var id = ready.Min!;
            ready.Remove(id);
            sorted.Add(Nodes[id]);

            foreach (var targetId in outgoingEdges[id])
            {
                incomingCounts[targetId]--;
                if (incomingCounts[targetId] == 0)
                    ready.Add(targetId);
            }
        }

        if (sorted.Count != Nodes.Count)
            return false;

        result = sorted.ToImmutable();
        return true;
    }
}

public class RenderPassNode
{
    public RenderPassInstanceModel Pass { get; set; } = null!;

    public string Id => Pass.Id;
}

public class RenderPassEdge
{
    // Source is the prerequisite; Target executes after Source.
    public RenderPassNode Source { get; set; } = null!;

    public RenderPassNode Target { get; set; } = null!;
}
