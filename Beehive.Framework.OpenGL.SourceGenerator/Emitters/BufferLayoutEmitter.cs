using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.OpenGL.SourceGenerator.Emitters;

public static class BufferLayoutEmitter
{
    public static FileGenerationNode Emit(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        return symbol.GenPartialClassFile(b => b
                .AddNode(ClassNode("GL", "public", "sealed")
                    .AddNodes(
                        ConstantBufferWrapper(symbol, model),
                        EmptyLineNode(),
                        StructuredBufferWrapper(symbol, model)
                    )
                )
            )
            .WithFileNamespace()
            .AddUsingLines(
                "System.Numerics",
                "Beehive.Framework.OpenGL.Rendering.Buffers"
            );
    }

    private static IEnumerable<IGenerationNode> WrapperProperties(BufferLayoutModel model, string reader, string writer)
    {
        foreach (var fieldModel in model.Fields)
        {
            // Skip Padding in Structure
            if (fieldModel.IsPadding) continue;

            string fieldType = fieldModel.Type switch
            {
                "uint" => "uint",
                "int" => "int",
                "float" => "float",
                "float2" => "Vector2",
                "float3" => "Vector3",
                "float4" => "Vector4",
                "matrix4x4" => "Matrix4x4",
                "layout" => $"{fieldModel.LayoutTypeName!}.Layout",
                _ => throw new InvalidOperationException() // Never Reach
            };

            // Arrays should always be provided in the form of `Span<T>`.
            if (fieldModel.ArrayLength > 0)
            {
                yield return PropertyWithAccessorsNode(fieldModel.Name, $"Span<{fieldType}>",
                    getter: $"get => {reader}.{fieldModel.Name}.AsSpan();",
                    setter: string.Empty,
                    keywords: ["public", "override"]);

                continue;
            }

            yield return PropertyWithAccessorsNode(fieldModel.Name, fieldType,
                getter: $"get => {reader}.{fieldModel.Name};",
                setter: $"set => {writer}.{fieldModel.Name} = value;",
                keywords: ["public", "override"]);
        }
    }

    private static BlockGenerationNode ConstantBufferWrapper(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        return ClassNode($"ConstantBufferWrapper : {symbol.Name}, IGLConstantBufferData<Layout>", keywords: ["public", "sealed"])
            .AddNode(FieldNode("_storage", "Layout", "private"))
            .AddEmptyLine()
            .AddNode(PropertyExpressionNode("IGLConstantBufferData<Layout>.Data", "ref Layout",
                expression: "ref _storage"
            ))
            .AddEmptyLine()
            .AddNodes(WrapperProperties(model, "_storage", "_storage"));
    }

    private static BlockGenerationNode StructuredBufferWrapper(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        return ClassNode($"StructuredBufferWrapper : {symbol.Name}, IGLStructuredBufferData<Layout>", keywords: ["public", "sealed"])
            .AddNodes(
                FieldExpressionNode("_storage", "GLStructuredBufferStorage<Layout>",
                    expression: "null!",
                    keywords: "private"
                ),
                FieldNode("_index", "int", "private")
            )
            .AddEmptyLine()
            .AddNodes(
                PropertyExpressionNode("IGLStructuredBufferData<Layout>.Storage", "ref readonly GLStructuredBufferStorage<Layout>",
                    expression: "ref _storage",
                    keywords: ["ref", "readonly"]
                ),
                MethodExpressionNode("void IGLStructuredBufferData<Layout>.Initialize(uint count)",
                    expression: "_storage = new GLStructuredBufferStorage<Layout>(checked((int)count))"
                ),
                MethodExpressionNode("void IGLStructuredBufferData<Layout>.SetIndex(uint index)",
                    expression: "_index = (int)index"
                )
            )
            .AddEmptyLine()
            .AddNodes(WrapperProperties(model, "_storage.Read(_index)", "_storage.Write(_index)"));
    }
}
