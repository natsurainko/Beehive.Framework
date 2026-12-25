using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PassEmitter
{
    public static FileGenerationNode Emit(RenderPassModel model, GeneratorRunningContext runningContext)
    {
        PassEmitterContext emitterContext = new(model, runningContext);

        return emitterContext.Class.GenPartialClassFile(file => file.AddNode(
                ClassNode(emitterContext.Class.InstanceConstructors.Single().BuildPrimaryConstructorForwarding("Metal"),
                        keywords: ["public", "sealed", "partial"])
                    .AddNodes(Fields(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Properties(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Methods(emitterContext))))
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "System.Collections.Generic",
                "System.Runtime.InteropServices",
                "Beehive.Framework.Metal.Graphics",
                "Beehive.Framework.Metal.Rendering",
                "Beehive.Framework.Metal.Rendering.Buffers",
                "Beehive.Framework.Rendering",
                "global::Metal.NET",
                "Silk.NET.Maths");
    }

    private sealed class PassEmitterContext
    {
        public RenderPassModel Model { get; }

        public INamedTypeSymbol Class { get; }

        public IReadOnlyDictionary<string, ResourceReference> References { get; }

        public DescriptorLayout DescriptorLayout { get; }

        public IReadOnlyDictionary<string, int> SamplerSlots { get; }

        public InputLayoutModel? InputLayout { get; }

        public PassEmitterContext(RenderPassModel model, GeneratorRunningContext runningContext)
        {
            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            References = ResourceReference.BuildLookup(model);
            DescriptorLayout = DescriptorLayout.Build(model);
            SamplerSlots = model.Resources.StaticSamplers
                .Select((sampler, slot) => (Id: sampler.Id, Slot: slot))
                .ToDictionary(sampler => sampler.Id, sampler => sampler.Slot, StringComparer.Ordinal);
            InputLayout = model.Type == RenderPassKindModel.Graphics && model.InputLayout is { } layout
                ? InputLayoutModel.Parse(runningContext.GetSymbol(layout.Class), runningContext.GetNumericsSymbols(),
                    runningContext.CancellationToken)
                : null;
        }
    }
}
