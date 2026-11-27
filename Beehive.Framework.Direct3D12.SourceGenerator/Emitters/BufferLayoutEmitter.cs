using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class BufferLayoutEmitter
{
    public static FileGenerationNode Emit(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        return symbol.GenPartialClassFile(b => b
                .AddNode(ClassNode("D3D12", "public", "sealed")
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
                "Beehive.Framework.Direct3D12.Rendering.Buffers"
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
        return ClassNode($"ConstantBufferWrapper : {symbol.Name}, ID3D12ConstantBufferData<Layout>", keywords: ["public", "sealed"])
            .AddNode(FieldNode("_storage", "Layout", "private"))
            .AddEmptyLine()
            .AddNode(PropertyExpressionNode("ID3D12ConstantBufferData<Layout>.Data", "ref readonly Layout",
                expression: "ref _storage",
                keywords: ["ref", "readonly"]
            ))
            .AddEmptyLine()
            .AddNodes(WrapperProperties(model, "_storage", "_storage"));
    }

    private static BlockGenerationNode StructuredBufferWrapper(INamedTypeSymbol symbol, BufferLayoutModel model)
    {
        return ClassNode($"StructuredBufferWrapper : {symbol.Name}, ID3D12StructuredBufferData<Layout>", keywords: ["public", "sealed"])
            .AddNodes(
                FieldExpressionNode("_storage", "D3D12StructuredBufferStorage<Layout>",
                    expression: "null!",
                    keywords: "private"
                ),
                FieldNode("_index", "int", "private")
            )
            .AddEmptyLine()
            .AddNodes(
                PropertyExpressionNode("ID3D12StructuredBufferData<Layout>.Storage", "ref readonly D3D12StructuredBufferStorage<Layout>",
                    expression: "ref _storage",
                    keywords: ["ref", "readonly"]
                ),
                MethodExpressionNode("void ID3D12StructuredBufferData<Layout>.Initialize(uint count)",
                    expression: "_storage = new D3D12StructuredBufferStorage<Layout>(checked((int)count))"
                ),
                MethodExpressionNode("void ID3D12StructuredBufferData<Layout>.SetIndex(uint index)",
                    expression: "_index = (int)index"
                )
            )
            .AddEmptyLine()
            .AddNodes(WrapperProperties(model, "_storage.Read(_index)", "_storage.Write(_index)"));
    }
}
