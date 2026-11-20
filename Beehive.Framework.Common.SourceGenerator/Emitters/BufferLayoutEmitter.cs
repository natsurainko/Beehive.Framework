using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class BufferLayoutEmitter
{
    public static FileGenerationNode Emit(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        List<IGenerationNode> inlineArrayNodes = [];
        
        return symbol.GenPartialClassFile(b => b
                .AddNodes(
                    LineNode("[StructLayout(LayoutKind.Sequential, Pack = 4)]"),
                    StructNode("Layout", "public")
                        .AddNodes(Fields(model, inlineArrayNodes))
                )
                .AddSpanLine() // Line-break formatting
                .AddNodes(inlineArrayNodes)
            )
            .WithFileNamespace()
            .AddUsingLines(
                "System.Numerics",
                "System.Runtime.CompilerServices",
                "System.Runtime.InteropServices",
                "Beehive.Framework.Rendering.Buffers"
            );
    }

    private static IEnumerable<IGenerationNode> Fields(BufferLayoutModel model,
        List<IGenerationNode> inlineArrayNodes)
    {
        HashSet<string> names = [with(StringComparer.Ordinal), .. model.Fields.Select(field => field.Name), "Layout"];
        int arrayIndex = 0;

        foreach (var field in model.Fields)
        {
            string fieldType = GetBufferLayoutFieldType(field);

            if (field.ArrayLength is { } length)
            {
                string arrayName;
                
                do { arrayName = $"__Array{arrayIndex++}"; }
                while (!names.Add(arrayName));

                inlineArrayNodes.AddRange(InlineArrayStructNode(arrayName, fieldType, length));
                fieldType = arrayName;
            }

            yield return FieldNode(field.Name, fieldType,
                keywords: field.IsPadding ? "private" : "public");
        }
    }

    private static IEnumerable<IGenerationNode> InlineArrayStructNode(string name, string elementType, int length)
    {
        yield return LineNode("[StructLayout(LayoutKind.Sequential, Pack = 4)]");
        yield return LineNode($"[InlineArray({length})]");
        yield return StructNode(name, "public")
            .AddNodes(
                FieldNode("_element0", elementType, "private"),
                EmptyLineNode(),
                MethodExpressionNode($"Span<{elementType}> AsSpan()", 
                    expression: $"MemoryMarshal.CreateSpan(ref _element0, {length})", 
                    keywords: "public")
            );
    }
}
