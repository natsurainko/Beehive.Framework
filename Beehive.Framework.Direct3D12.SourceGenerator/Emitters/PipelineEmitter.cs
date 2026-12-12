using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PipelineEmitter
{
    public static FileGenerationNode Emit(
        RenderPipelineModel model,
        ImmutableDictionary<string, RenderPassModel> definitions,
        GeneratorRunningContext runningContext)
    {
        PipelineEmitterContext emitterContext = new(model, definitions, runningContext);

        return emitterContext.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode("D3D12(IWindowSurface windowSurface, D3D12GraphicsDevice graphicsDevice, IServiceProvider serviceProvider)" +
                              " : D3D12RenderPipeline(windowSurface, graphicsDevice)", keywords: ["public", "sealed", "unsafe"])
                        .AddNodes(Fields(emitterContext))
                        .AddSpanLine()
                        .AddNodes(Methods(emitterContext))
                )
                .AddSpanLine()
                .AddNode(ProviderClass(model))
            )
            .AddSpanLine()
            .AddNode(ExtensionsClass(model))
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "System.Collections.Generic",
                "System.Runtime.InteropServices",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Hosting",
                "Beehive.Framework.Runtime",
                "Beehive.Framework.Rendering",
                "Beehive.Framework.Windowing",
                "Beehive.Framework.Direct3D12.Graphics",
                "Beehive.Framework.Direct3D12.Helpers",
                "Beehive.Framework.Direct3D12.Rendering",
                "Beehive.Framework.Direct3D12.Rendering.Buffers",
                "Microsoft.Extensions.DependencyInjection",
                "Microsoft.Extensions.DependencyInjection.Extensions",
                "Silk.NET.Direct3D12",
                "Silk.NET.Maths"
            );
    }

    private class PipelineEmitterContext
    {
        private readonly HashSet<string> _directUpdatePasses = new(StringComparer.Ordinal);

        public bool ShouldGenerateMembers { get; }

        public ImmutableArray<RenderPassNode> SortedNodes { get; } = [];

        public ImmutableArray<RenderPassNode> UpdatableNodes { get; } = [];

        public RenderPipelineModel Model { get; }

        public INamedTypeSymbol Class { get; }

        public ImmutableDictionary<string, RenderPassModel> Definitions { get; }

        public ImmutableDictionary<string, RenderResourceModel> ResourcesById { get; }

        public ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>> PassResourceUsages { get; } = ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>>.Empty;

        public ImmutableDictionary<string, ResourceUsageFlags> PipelineResourceUsages { get; } = ImmutableDictionary<string, ResourceUsageFlags>.Empty;

        public ImmutableArray<PassBarrierPlan> BarrierPlans { get; private set; } = [];

        public ImmutableArray<BarrierTransition> NextFrameBarriers { get; private set; } = [];

        public ImmutableDictionary<string, ImmutableDictionary<string, BarrierState>> PassInitialStates { get; private set; } = ImmutableDictionary<string, ImmutableDictionary<string, BarrierState>>.Empty;

        public ImmutableDictionary<string, BarrierState> PipelineResourceInitialStates { get; private set; } = ImmutableDictionary<string, BarrierState>.Empty;

        public int BarrierCount => BarrierPlans.Sum(plan => plan.Barriers.Length) + NextFrameBarriers.Length;

        public bool CanCallUpdateDirectly(string passId) => _directUpdatePasses.Contains(passId);

        public PipelineEmitterContext(
            RenderPipelineModel model,
            ImmutableDictionary<string, RenderPassModel> definitions,
            GeneratorRunningContext runningContext)
        {
            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            Definitions = definitions;
            ResourcesById = model.Resources.Items
                .ToImmutableDictionary(resource => resource.Id, resource => resource, StringComparer.Ordinal);

            var graph = RenderPipelineGraphBuilder.Build(model, definitions);
            if (!graph.TryTopologicalSort(out var topologicalSort) || topologicalSort.IsEmpty) return;

            SortedNodes = topologicalSort;
            ShouldGenerateMembers = true;
            PassResourceUsages = graph.PassResourceUsages;
            PipelineResourceUsages = graph.PipelineResourceUsages;

            (BarrierPlans, NextFrameBarriers, PassInitialStates, PipelineResourceInitialStates) =
                BuildBarrierPlans(definitions, SortedNodes, ResourcesById);

            var updateInterface = runningContext.GetSymbol("Beehive.Framework.Runtime.IGameUpdate");
            UpdatableNodes = SortedNodes
                .Where(node =>
                {
                    var definition = Definitions[node.Id];
                    var definitionClass = runningContext.GetSymbol(definition.Class);
                    return definitionClass.IsInterfaceImplemented(updateInterface);
                })
                .ToImmutableArray();

            var updateMethod = updateInterface.GetMembers("Update").OfType<IMethodSymbol>().FirstOrDefault();
            foreach (var node in UpdatableNodes)
            {
                var definitionClass = runningContext.GetSymbol(Definitions[node.Id].Class);
                if (definitionClass.IsPublicImplicitImplementation(updateMethod))
                    _directUpdatePasses.Add(node.Id);
            }
        }
    }
}
