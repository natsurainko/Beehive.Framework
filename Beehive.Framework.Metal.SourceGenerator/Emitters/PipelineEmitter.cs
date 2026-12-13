using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PipelineEmitter
{
    public static FileGenerationNode Emit(
        RenderPipelineModel model,
        ImmutableDictionary<string, RenderPassModel> definitions,
        GeneratorRunningContext runningContext)
    {
        PipelineEmitterContext emitterContext = new(model, definitions, runningContext);

        return emitterContext.Class.GenPartialClassFile(file => file
                .AddNode(ClassNode("Metal(IWindowSurface windowSurface, MetalGraphicsDevice graphicsDevice, IServiceProvider serviceProvider)" +
                                   " : MetalRenderPipeline(windowSurface, graphicsDevice)", keywords: ["public", "sealed"])
                    .AddNodes(Fields(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Methods(emitterContext)))
                .AddSpanLine()
                .AddNode(ProviderClass(model)))
            .AddSpanLine()
            .AddNode(ExtensionsClass(emitterContext.Class.Name, model))
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "System.Collections.Generic",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Hosting",
                "Beehive.Framework.Metal.Graphics",
                "Beehive.Framework.Metal.Rendering",
                "Beehive.Framework.Metal.Rendering.Buffers",
                "Beehive.Framework.Rendering",
                "Beehive.Framework.Runtime",
                "Beehive.Framework.Windowing",
                "global::Metal.NET",
                "Microsoft.Extensions.DependencyInjection",
                "Microsoft.Extensions.DependencyInjection.Extensions",
                "Silk.NET.Maths");
    }

    private static string PassField(string id) => $"_pass{id}";

    private static string PassTextureUsagesField(string id) => $"_pass{id}TextureUsages";

    private sealed class PipelineEmitterContext
    {
        public RenderPipelineModel Model { get; }

        public INamedTypeSymbol Class { get; }

        public ImmutableDictionary<string, RenderPassModel> Definitions { get; }

        public RenderPipelineGraph Graph { get; }

        public ImmutableArray<RenderPassNode> SortedNodes { get; }

        public ImmutableArray<RenderPassNode> UpdatableNodes { get; }

        public PipelineEmitterContext(
            RenderPipelineModel model,
            ImmutableDictionary<string, RenderPassModel> definitions,
            GeneratorRunningContext runningContext)
        {
            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            Definitions = definitions;
            Graph = RenderPipelineGraphBuilder.Build(model, definitions);
            if (!Graph.TryTopologicalSort(out var nodes))
                throw new GeneratorAbortException(); // The common analyzer diagnoses cycles.

            SortedNodes = nodes;
            var update = runningContext.GetSymbol("Beehive.Framework.Runtime.IGameUpdate");
            UpdatableNodes = nodes.Where(node => runningContext.GetSymbol(definitions[node.Id].Class)
                .IsInterfaceImplemented(update)).ToImmutableArray();
        }
    }
}
