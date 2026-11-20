using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class PassEmitter
{
    public static FileGenerationNode Emit(RenderPassModel model)
    {
        return model.Class.GenPartialClassFile(b => b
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
        // 1. Generate IConstantBuffer & IStructuredBuffer public members
        //    Currently ConstantBuffer and StructuredBuffer can only be imported as parameters.
        foreach (var parameterModel in model.Parameters.Values)
        {
            string? propertyType = parameterModel switch
            {
                RenderPassModel.ConstantBufferParameterModel constantBufferModel => GetConstantBufferType(constantBufferModel),
                RenderPassModel.StructuredBufferParameterModel structuredBufferModel => GetStructuredBufferType(structuredBufferModel),
                _ => null
            };
            
            if (propertyType is null) continue;
            yield return PropertyWithAccessorsNode(parameterModel.Name, propertyType,
                setter: "protected set;",
                keywords: "public");
        }
    }
    
    private static IGenerationNode? TargetClass(RenderPassModel passModel)
    {
        // If Target is not included, the Target constant class will not be generated
        if (passModel.Targets.IsEmpty) return null;

        var classNode = ClassNode("Targets", "public", "static");
        for (var index = 0; index < passModel.Targets.Length; index++)
        {
            classNode.AddNode(
                FieldExpressionNode(passModel.Targets[index].Resource, "uint",
                    expression: index.ToString(),
                    keywords: ["public", "const"])
            );
        }

        return classNode;
    }
}
