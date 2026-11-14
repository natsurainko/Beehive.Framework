using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class BufferLayoutEmitter
{
    public static CompilationUnitSyntax Emit(INamedTypeSymbol typeSymbol, BufferLayoutModel model)
    {
        return PartialDeclarationForSymbol(typeSymbol, c => c
            .AddMembers(
                ClassDeclaration("D3D12")
                    .AddModifiers(
                        Token(SyntaxKind.PublicKeyword),
                        Token(SyntaxKind.SealedKeyword)
                    )
                    .AddMembers(
                        ConstantBufferWrapper(typeSymbol, model)
                    )
            ), c => c
            .AddUsings(
                UsingDirective(ParseName("System.Numerics")),
                UsingDirective(ParseName("Beehive.Framework.Direct3D12.Rendering.Buffers"))
            )
        );
    }

    public static ClassDeclarationSyntax ConstantBufferWrapper(INamedTypeSymbol typeSymbol, BufferLayoutModel model)
    {
        List<PropertyDeclarationSyntax> properties = [];

        foreach (var bufferFieldModel in model.Fields)
        {
            if (bufferFieldModel.IsPadding) continue;

            string typeName = bufferFieldModel.Type switch
            {
                FieldTypeKind.Float => "float",
                FieldTypeKind.Layout => $"{bufferFieldModel.LayoutTypeName!}.Layout",
                _ => bufferFieldModel.Type.ToString()
            };
            
            properties.Add(
                PropertyDeclaration(ParseTypeName(typeName), bufferFieldModel.Name)
                    .AddModifiers(
                        Token(SyntaxKind.PublicKeyword),
                        Token(SyntaxKind.OverrideKeyword)
                    )
                    .WithAccessorList(AccessorList(List([
                        AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                            .WithExpressionBody(ArrowExpressionClause(ParseExpression($"_storage.{bufferFieldModel.Name}")))
                            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                        AccessorDeclaration(SyntaxKind.SetAccessorDeclaration)
                            .WithExpressionBody(ArrowExpressionClause(ParseExpression($"_storage.{bufferFieldModel.Name} = value")))
                            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
                    ])))
            );
        }

        return ClassDeclaration("ConstantBufferWrapper")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.SealedKeyword)
            )
            .AddBaseListTypes(
                SimpleBaseType(ParseTypeName(typeSymbol.Name)),
                SimpleBaseType(ParseTypeName("ID3D12ConstantBufferData<Layout>"))
            )
            .AddMembers(
                FieldDeclaration(
                        VariableDeclaration(ParseTypeName("Layout"))
                            .AddVariables(VariableDeclarator("_storage"))
                    )
                    .AddModifiers(
                        Token(SyntaxKind.PrivateKeyword)
                    ),
                PropertyDeclaration(ParseTypeName("Layout"), "ID3D12ConstantBufferData<Layout>.Data")
                    .AddModifiers(
                        Token(SyntaxKind.RefKeyword),
                        Token(SyntaxKind.ReadOnlyKeyword)
                    )
                    .WithExpressionBody(ArrowExpressionClause(ParseExpression("ref _storage")))
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
            )
            .AddMembers([.. properties]);
    }
}
