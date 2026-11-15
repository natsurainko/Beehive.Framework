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
                        ConstantBufferWrapper(typeSymbol, model),
                        StructuredBufferWrapper(typeSymbol, model)
                    )
            ), c => c
            .AddUsings(
                UsingDirective(ParseName("System.Numerics")),
                UsingDirective(ParseName("Beehive.Framework.Direct3D12.Rendering.Buffers"))
            )
        );
    }

    private static PropertyDeclarationSyntax[] WrapperProperties(BufferLayoutModel model, string readExpression, string writeExpression)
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
                            .WithExpressionBody(ArrowExpressionClause(ParseExpression($"{readExpression}.{bufferFieldModel.Name}")))
                            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                        AccessorDeclaration(SyntaxKind.SetAccessorDeclaration)
                            .WithExpressionBody(ArrowExpressionClause(ParseExpression($"{writeExpression}.{bufferFieldModel.Name} = value")))
                            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
                    ])))
            );
        }

        return [.. properties];
    }

    public static ClassDeclarationSyntax ConstantBufferWrapper(INamedTypeSymbol typeSymbol, BufferLayoutModel model)
    {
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
            .AddMembers(WrapperProperties(model, "_storage", "_storage"));
    }

    public static ClassDeclarationSyntax StructuredBufferWrapper(INamedTypeSymbol typeSymbol, BufferLayoutModel model)
    {
        return ClassDeclaration("StructuredBufferWrapper")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.SealedKeyword)
            )
            .AddBaseListTypes(
                SimpleBaseType(ParseTypeName(typeSymbol.Name)),
                SimpleBaseType(ParseTypeName("ID3D12StructuredBufferData<Layout>"))
            )
            .AddMembers(
                FieldDeclaration(
                        VariableDeclaration(ParseTypeName("D3D12StructuredBufferStorage<Layout>"))
                            .AddVariables(VariableDeclarator("_storage")
                                .WithInitializer(EqualsValueClause(ParseExpression("null!"))))
                    )
                    .AddModifiers(Token(SyntaxKind.PrivateKeyword)),
                FieldDeclaration(
                        VariableDeclaration(PredefinedType(Token(SyntaxKind.IntKeyword)))
                            .AddVariables(VariableDeclarator("_index"))
                    )
                    .AddModifiers(Token(SyntaxKind.PrivateKeyword)),
                PropertyDeclaration(ParseTypeName("D3D12StructuredBufferStorage<Layout>"),
                        "ID3D12StructuredBufferData<Layout>.Storage")
                    .AddModifiers(
                        Token(SyntaxKind.RefKeyword),
                        Token(SyntaxKind.ReadOnlyKeyword)
                    )
                    .WithExpressionBody(ArrowExpressionClause(ParseExpression("ref _storage")))
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "Initialize")
                    .WithExplicitInterfaceSpecifier(
                        ExplicitInterfaceSpecifier(ParseName("ID3D12StructuredBufferData<Layout>")))
                    .AddParameterListParameters(
                        Parameter(Identifier("count"))
                            .WithType(PredefinedType(Token(SyntaxKind.UIntKeyword))))
                    .WithExpressionBody(ArrowExpressionClause(
                        ParseExpression("_storage = new D3D12StructuredBufferStorage<Layout>(checked((int)count))")))
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "SetIndex")
                    .WithExplicitInterfaceSpecifier(
                        ExplicitInterfaceSpecifier(ParseName("ID3D12StructuredBufferData<Layout>")))
                    .AddParameterListParameters(
                        Parameter(Identifier("index"))
                            .WithType(PredefinedType(Token(SyntaxKind.UIntKeyword))))
                    .WithExpressionBody(ArrowExpressionClause(ParseExpression("_index = (int)index")))
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
            )
            .AddMembers(WrapperProperties(model, "_storage.Read(_index)", "_storage.Write(_index)"));
    }
}
