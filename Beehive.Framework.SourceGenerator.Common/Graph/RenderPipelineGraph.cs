using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Common.Diagnostics;
using Beehive.Framework.SourceGenerator.Common.Helpers;
using Beehive.Framework.SourceGenerator.Common.Models;

namespace Beehive.Framework.SourceGenerator.Common.Graph;

public class RenderPipelineGraph
{
    public RenderPipelineModel Pipeline { get; set; } = null!;

    public ImmutableDictionary<string, RenderPassNode> Nodes { get; set; } = ImmutableDictionary<string, RenderPassNode>.Empty;

    public ImmutableArray<RenderPassEdge> Edges { get; set; } = ImmutableArray<RenderPassEdge>.Empty;
    
    // Source is the prerequisite; Target executes after Source.
    // Sorts every node currently in this graph without modifying the graph.
    // Warnings do not cause failure. A cycle returns false and an empty result.
    public bool TryTopologicalSort(DiagnosticsCollection diagnostics, out ImmutableArray<RenderPassNode> result)
    {
        result = ImmutableArray<RenderPassNode>.Empty;

        var incomingCounts = Nodes.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var outgoingEdges = Nodes.Keys.ToDictionary(
            id => id,
            _ => new Dictionary<string, RenderPassEdge>(StringComparer.Ordinal),
            StringComparer.Ordinal);

        foreach (var edge in Edges)
        {
            var outgoing = outgoingEdges[edge.Source.Id];
            if (outgoing.ContainsKey(edge.Target.Id)) continue;

            // Several declarations may represent the same ordering constraint.
            // Preserve the original Edges; count each pair only once for sorting.
            outgoing.Add(edge.Target.Id, edge);
            incomingCounts[edge.Target.Id]++;
        }

        var ready = new SortedSet<string>(
            incomingCounts.Where(pair => pair.Value == 0).Select(pair => pair.Key),
            StringComparer.Ordinal);

        var sorted = ImmutableArray.CreateBuilder<RenderPassNode>(Nodes.Count);
        ImmutableArray<string> ambiguousPasses = ImmutableArray<string>.Empty;

        while (ready.Count > 0)
        {
            if (ready.Count > 1 && ambiguousPasses.IsEmpty)
                ambiguousPasses = ready.ToImmutableArray();

            var id = ready.Min!;
            ready.Remove(id);
            sorted.Add(Nodes[id]);

            foreach (var targetId in outgoingEdges[id].Keys)
            {
                incomingCounts[targetId]--;
                if (incomingCounts[targetId] == 0)
                    ready.Add(targetId);
            }
        }

        if (sorted.Count != Nodes.Count)
        {
            // Kahn's remaining nodes also include nodes blocked by a cycle.
            // Find an actual cycle instead of reporting all remaining nodes.
            var states = Nodes.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
            var path = new List<string>();

            foreach (var id in Nodes.Keys.OrderBy(id => id, StringComparer.Ordinal))
                if (incomingCounts[id] > 0 && states[id] == 0 && Visit(id))
                    break;

            return false;

            bool Visit(string id)
            {
                states[id] = 1;
                path.Add(id);

                foreach (var targetId in outgoingEdges[id].Keys.OrderBy(key => key, StringComparer.Ordinal))
                {
                    if (incomingCounts[targetId] == 0) continue;
                    if (states[targetId] == 1)
                    {
                        var cycle = path.Skip(path.IndexOf(targetId)).Concat(new[] { targetId });
                        var edge = outgoingEdges[id][targetId];
                        var attributeName = edge.Declaration switch
                        {
                            RenderPipelineModel.PassDependencyModel => "Pass",
                            RenderPipelineModel.ResourceBindingModel => "SourcePass",
                            _ => null
                        };

                        XObject location = edge.Declaration.XElement;
                        if (attributeName != null && edge.Declaration.XElement.Attribute(attributeName) is { } attribute)
                            location = attribute;

                        diagnostics.ReportAt(RenderGraphDiagnostics.DependencyCycle, edge.Declaration.XmlFile, location, string.Join(" -> ", cycle));
                        return true;
                    }

                    if (states[targetId] == 0 && Visit(targetId)) return true;
                }

                path.RemoveAt(path.Count - 1);
                states[id] = 2;
                return false;
            }
        }

        // Only report ambiguity after confirming that a valid ordering exists.
        if (!ambiguousPasses.IsEmpty)
            diagnostics.ReportAt(RenderGraphDiagnostics.AmbiguousExecutionOrder,
                Pipeline, string.Join(", ", ambiguousPasses));

        result = sorted.ToImmutable();
        return true;
    }
}

public class RenderPassNode
{
    public RenderPipelineModel.RenderPassReferenceModel Pass { get; set; } = null!;

    public string Id => Pass.Id;
}

public class RenderPassEdge
{
    public RenderPassNode Source { get; set; } = null!;

    public RenderPassNode Target { get; set; } = null!;
    
    public BaseXmlModel Declaration { get; set; } = null!;
}
