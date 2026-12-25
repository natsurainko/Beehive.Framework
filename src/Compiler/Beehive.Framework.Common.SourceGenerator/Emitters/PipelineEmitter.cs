using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class PipelineEmitter
{
    public static FileGenerationNode Emit(RenderPipelineModel model, INamedTypeSymbol classSymbol)
    {
        return classSymbol.GenPartialClassFile(b => b
                .AddNodes(Properties(model))
                .AddSpanLine()
                .AddNodes(PartialMethods())
            )
            .WithFileNamespace()
            .AddUsingLines(
                "Beehive.Framework.Graphics.Buffers"
            );
    }
    
    private static IEnumerable<IGenerationNode> Properties(RenderPipelineModel model)
    {
        var resources = model.Resources;

        // 1. Generate IConstantBuffer public members
        foreach (var constantBufferModel in resources.ConstantBuffers)
        {
            yield return PropertyWithAccessorsExpressionNode(constantBufferModel.Id, GetConstantBufferType(constantBufferModel),
                expression: "null!",
                setter: "protected set;",
                keywords: "public");
        }

        // 2. Generate IStructuredBuffer public members
        foreach (var structuredBufferModel in resources.StructuredBuffers)
        {
            yield return PropertyWithAccessorsExpressionNode(structuredBufferModel.Id, GetStructuredBufferType(structuredBufferModel),
                expression: "null!",
                setter: "protected set;",
                keywords: "public");
        }
    }

    private static IEnumerable<IGenerationNode> PartialMethods()
    {
        yield return LineNode("partial void OnBeforeUpload();");
        yield return LineNode("partial void OnBeforeExecute();");
    }
}
