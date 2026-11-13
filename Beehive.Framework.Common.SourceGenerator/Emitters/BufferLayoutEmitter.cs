using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class BufferLayoutEmitter
{
    public static CompilationUnitSyntax Emit(INamedTypeSymbol typeSymbol, BufferLayoutModel model)
    {
        List<MemberDeclarationSyntax> arrayDeclarations = [];
        
        var layout = StructDeclaration("Layout")
            .AddModifiers(Token(SyntaxKind.PublicKeyword))
            .AddAttributeLists(AttributeStructLayoutSequential())
            .AddMembers([..
                DataField(model, arrayDeclarations)
            ])
            .AddMembers([.. arrayDeclarations]);

        return PartialDeclarationForSymbol(
            typeSymbol,
            declaration => declaration.AddMembers(layout));
    }

    private static IEnumerable<FieldDeclarationSyntax> DataField(BufferLayoutModel model, 
        List<MemberDeclarationSyntax> arrayDeclarations)
    {
        HashSet<string> names = new( model.Fields.Select(field => field.Name), StringComparer.Ordinal) { "Layout" };
        var arrayIndex = 0;

        foreach (var field in model.Fields)
        {
            var type = GetFieldType(field);

            if (field.ArrayLength is { } length)
            {
                string arrayName;
                
                do { arrayName = $"__Array{arrayIndex++}"; }
                while (!names.Add(arrayName));

                arrayDeclarations.Add(StructInlineArray(arrayName, type, length));
                type = IdentifierName(arrayName);
            }

            yield return Field(field.Name, type, field.IsPadding ? SyntaxKind.PrivateKeyword : SyntaxKind.PublicKeyword);
        }
    }

    private static TypeSyntax GetFieldType(BufferLayoutModel.BufferFieldModel field)
    {
        var name = field.Type switch
        {
            FieldTypeKind.Float => "float",
            FieldTypeKind.Vector2 => "global::System.Numerics.Vector2",
            FieldTypeKind.Vector3 => "global::System.Numerics.Vector3",
            FieldTypeKind.Vector4 => "global::System.Numerics.Vector4",
            FieldTypeKind.Matrix4x4 => "global::System.Numerics.Matrix4x4",
            _ => $"global::{field.LayoutTypeName}.Layout"
        };

        return ParseTypeName(name);
    }

    private static FieldDeclarationSyntax Field(string name, TypeSyntax type, SyntaxKind access) =>
        FieldDeclaration(VariableDeclaration(type).AddVariables(VariableDeclarator(name)))
            .AddModifiers(Token(access));

    private static StructDeclarationSyntax StructInlineArray(string name, TypeSyntax elementType, int length)
    {
        return StructDeclaration(name)
            .AddModifiers(Token(SyntaxKind.PublicKeyword))
            .AddAttributeLists(
                AttributeInlineArray(length),
                AttributeStructLayoutSequential())
            .AddMembers(
                Field("_element0", elementType, SyntaxKind.PrivateKeyword)
            );
    }

    private static AttributeListSyntax AttributeStructLayoutSequential()
    {
        return AttributeList(SingletonSeparatedList(
            Attribute(ParseName( "global::System.Runtime.InteropServices.StructLayoutAttribute"))
                    .AddArgumentListArguments(
                        AttributeArgument(ParseExpression( "global::System.Runtime.InteropServices.LayoutKind.Sequential")),
                        AttributeArgument(LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(4)))
                            .WithNameEquals(NameEquals(IdentifierName("Pack")))
                    )
        ));
    }

    private static AttributeListSyntax AttributeInlineArray(int length)
    {
        return AttributeList(SingletonSeparatedList(
            Attribute(ParseName( "global::System.Runtime.CompilerServices.InlineArrayAttribute"))
                    .AddArgumentListArguments(
                        AttributeArgument(LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(length)))
                    )
        ));
    }
}
