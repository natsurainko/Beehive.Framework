using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class PassEmitter
{
    public static FileGenerationNode Emit(RenderPassModel model, INamedTypeSymbol classSymbol)
    {
        return classSymbol.GenPartialClassFile(b => b
            .AddNodes(Properties(model))
            .AddSpanLine() // Line-break formatting
            .AddNode(TargetClass(model))
        )
        .WithFileNamespace()
        .AddUsingLines(
            "Beehive.Framework.Rendering.Buffers"
        );
    }

    private static IEnumerable<IGenerationNode> Properties(RenderPassModel model)
    {
        var parameters = model.Parameters;

        // 1. Generate IConstantBuffer public members
        foreach (var constantBufferModel in parameters.ConstantBuffers)
        {
            yield return PropertyWithAccessorsExpressionNode(constantBufferModel.Name, GetConstantBufferType(constantBufferModel),
                expression: "null!",
                setter: "protected set;",
                keywords: "public");
        }

        // 2. Generate IStructuredBuffer public members
        foreach (var structuredBufferModel in parameters.StructuredBuffers)
        {
            yield return PropertyWithAccessorsExpressionNode(structuredBufferModel.Name, GetStructuredBufferType(structuredBufferModel),
                expression: "null!",
                setter: "protected set;",
                keywords: "public");
        }
    }
    
    private static IGenerationNode? TargetClass(RenderPassModel model)
    {
        // If Target is not included, the Target constant class will not be generated
        if (model.Targets.Count == 0) return null;

        // Indexes must match the backend target-handle layout: color targets first, depth-stencil last.
        var classNode = ClassNode("Targets", "public", "static");
        var index = 0;

        foreach (var colorTarget in model.Targets.ColorTargets)
        {
            classNode.AddNode(
                FieldExpressionNode(colorTarget.Resource, "uint",
                    expression: index.ToString(),
                    keywords: ["public", "const"])
            );

            index++;
        }

        if (model.Targets.DepthStencilTarget is not null)
        {
            classNode.AddNode(
                FieldExpressionNode(model.Targets.DepthStencilTarget.Resource, "uint",
                    expression: index.ToString(),
                    keywords: ["public", "const"])
            );
        }

        return classNode;
    }
}
