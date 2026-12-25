using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static class BufferLayoutEmitter
{
    public static FileGenerationNode Emit(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        var wrapper = ClassNode($"Metal : {symbol.Name}, IMetalBufferData<Layout>", "public", "sealed")
            .AddNode(FieldExpressionNode("_values", "Layout[]", "null!", "private"))
            .AddNode(FieldNode("_index", "int", "private"))
            .AddSpanLine()
            .AddNode(MethodExpressionNode("void IMetalBufferData<Layout>.Initialize(Layout[] values, int index)",
                "(_values, _index) = (values, index)"));

        foreach (var field in model.Fields.Where(field => !field.IsPadding))
        {
            string type = field.Type switch
            {
                "float2" => "Vector2",
                "float3" => "Vector3",
                "float4" => "Vector4",
                "matrix4x4" => "Matrix4x4",
                "layout" => $"{field.LayoutTypeName!.GetQualifiedTypeName()}.Layout",
                _ => field.Type
            };
            string value = $"_values[_index].{field.Name}";
            wrapper.AddSpanLine();
            if (field.ArrayLength.HasValue)
            {
                wrapper.AddNode(PropertyExpressionNode(field.Name, $"Span<{type}>", $"{value}.AsSpan()", "public", "override"));
            }
            else
            {
                wrapper.AddNode(PropertyWithAccessorsNode(field.Name, type, $"get => {value};", $"set => {value} = value;",
                    "public", "override"));
            }
        }

        return symbol.GenPartialClassFile(file => file.AddNode(wrapper))
            .WithFileNamespace()
            .AddUsingLines("System", "System.Numerics", "Beehive.Framework.Metal.Rendering.Buffers");
    }
}
