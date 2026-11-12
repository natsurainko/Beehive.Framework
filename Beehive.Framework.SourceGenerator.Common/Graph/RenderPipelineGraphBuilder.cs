using Beehive.Framework.SourceGenerator.Common.Diagnostics;
using Beehive.Framework.SourceGenerator.Common.Helpers;
using Beehive.Framework.SourceGenerator.Common.Models;

namespace Beehive.Framework.SourceGenerator.Common.Graph;

public static class RenderPipelineGraphBuilder
{
    public static RenderPipelineGraph Build(RenderPipelineModel pipeline, DiagnosticsCollection diagnostics)
    {
        var nodes = pipeline.Passes.Values
            .ToImmutableDictionary(
                pass => pass.Id,
                pass => new RenderPassNode { Pass = pass });
        
        var edges = ImmutableArray.CreateBuilder<RenderPassEdge>();

        foreach (var node in nodes.Values)
        {
            foreach (var dependency in node.Pass.Dependencies)
            {
                AddEdge(dependency.Pass, node, dependency, "Pass");
            }
            
            foreach (var binding in node.Pass.Bindings.Values)
            {
                if (binding.Resource != null ||
                    binding.SourcePass == null ||
                    binding.Output == null)
                    continue; // Never Reach

                AddEdge(binding.SourcePass, node, binding, "SourcePass");
            }
        }
        
        return new RenderPipelineGraph
        {
            Pipeline = pipeline,
            Nodes = nodes,
            Edges = edges.ToImmutable()
        };
        
        void AddEdge(string sourceId, RenderPassNode target, BaseXmlModel declaration, string attributeName)
        {
            if (!nodes.TryGetValue(sourceId, out var source))
            {
                diagnostics.ReportAt(
                    RenderGraphDiagnostics.PassNotFound,
                    declaration.XmlFile,
                    declaration.XElement.Attribute(attributeName),
                    target.Id, sourceId);

                return;
            }

            edges.Add(new RenderPassEdge
            {
                Source = source,
                Target = target,
                Declaration = declaration
            });
        }
    }
}
