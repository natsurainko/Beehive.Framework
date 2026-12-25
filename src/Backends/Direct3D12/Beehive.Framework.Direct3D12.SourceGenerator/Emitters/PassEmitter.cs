using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PassEmitter
{
    public static FileGenerationNode Emit(RenderPassModel model, GeneratorRunningContext runningContext)
    {
        PassEmitterContext emitterContext = new(model, runningContext);

        return emitterContext.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode(
                        emitterContext.Class.InstanceConstructors
                            .Single()
                            .BuildPrimaryConstructorForwarding("D3D12"),
                        keywords: ["public", "unsafe", "sealed", "partial"]
                    )
                    .AddNodes(Fields(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Properties(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Methods(emitterContext))
                )
            )
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "System.Collections.Generic",
                "System.Runtime.InteropServices",
                "Beehive.Framework.Content",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Direct3D12.Graphics",
                "Beehive.Framework.Direct3D12.Graphics.Command",
                "Beehive.Framework.Direct3D12.Graphics.Descriptor",
                "Beehive.Framework.Direct3D12.Helpers",
                "Beehive.Framework.Direct3D12.Rendering",
                "Beehive.Framework.Direct3D12.Rendering.Buffers",
                "Beehive.Framework.Rendering",
                "Silk.NET.Core.Native",
                "Silk.NET.Direct3D12",
                "Silk.NET.Maths"
            );
    }

    private class PassEmitterContext
    {
        public RenderPassModel Model { get; }

        public INamedTypeSymbol Class { get; }

        public bool CanCallExecuteDirectly { get; }

        public ColorTargetModel? BackBufferTarget { get; }

        public DepthStencilTargetModel? DepthStencilTarget { get; }

        public InputLayoutModel? InputLayout { get; }

        public DescriptorLayout DescriptorLayout { get; }

        public IReadOnlyDictionary<string, ResourceReference> References { get; }

        public PassEmitterContext(RenderPassModel model, GeneratorRunningContext runningContext)
        {
            var renderPassInterface = runningContext.GetSymbol("Beehive.Framework.Rendering.IRenderPass");
            var executeMethod = renderPassInterface.GetMembers("Execute").OfType<IMethodSymbol>().FirstOrDefault();

            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            CanCallExecuteDirectly = Class.IsPublicImplicitImplementation(executeMethod);
            DepthStencilTarget = model.Targets.DepthStencilTarget;
            References = ResourceReference.BuildLookup(model);

            var backBufferName = model.Parameters.BackBuffer?.Name;
            BackBufferTarget = backBufferName is not null
                ? model.Targets.ColorTargets.FirstOrDefault(target => target.Resource == backBufferName)
                : null;

            InputLayout = model.InputLayout is not null && !string.IsNullOrEmpty(model.InputLayout.Class)
                ? InputLayoutModel.Parse(runningContext.GetSymbol(model.InputLayout.Class), runningContext.GetNumericsSymbols(), runningContext.CancellationToken)
                : null;

            DescriptorLayout = DescriptorLayout.Build(model);
        }

        public ResourceReference Resolve(string reference) => References.TryGetValue(reference, out ResourceReference? resourceReference)
            ? resourceReference
            : throw new InvalidOperationException($"Resource '{reference}' is not declared by the pass '{Model.Class}'.");
    }
}
