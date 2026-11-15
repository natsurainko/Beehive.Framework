using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class PassEmitter
{
    public static CompilationUnitSyntax Emit(RenderPassModel passModel)
    {
        List<MemberDeclarationSyntax> commonMembers = [];
        
        if (passModel.Parameters.Count > 0)
        {
            foreach (var parameterModel in passModel.Parameters.Values)
            {
                if (parameterModel is RenderPassModel.ConstantBufferParameterModel constantBufferParameterModel)
                    commonMembers.Add(ConstantBufferProperty(constantBufferParameterModel));
                else if (parameterModel is RenderPassModel.StructuredBufferParameterModel structuredBufferParameterModel)
                    commonMembers.Add(StructuredBufferProperty(structuredBufferParameterModel));
            }
        }
        
        if (passModel.Targets.Length > 0)
            commonMembers.Add(TargetConstantFields(passModel));

        return PartialDeclarationForSymbol(passModel.Class, c => c
            .AddMembers([..commonMembers]), c => c
            .AddUsings(
                UsingDirective(ParseName("Beehive.Framework.Rendering.Buffers"))
            )
        );
    }
    
    private static ClassDeclarationSyntax TargetConstantFields(RenderPassModel passModel)
    {
        uint slot = 0;
        return ClassDeclaration("Targets")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.StaticKeyword))
            .AddMembers([.. 
                passModel.Targets.Select(targetModel => FieldPublicConstantUInt(targetModel.Resource, slot++))
            ]);
    }

    private static PropertyDeclarationSyntax ConstantBufferProperty(RenderPassModel.ConstantBufferParameterModel parameterModel) 
        => PropertyPublicGetSet(
            parameterModel.Name,
            ParseTypeName($"IConstantBuffer<{parameterModel.Class.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>"));

    private static PropertyDeclarationSyntax StructuredBufferProperty(RenderPassModel.StructuredBufferParameterModel parameterModel)
        => PropertyPublicGetSet(
            parameterModel.Name,
            ParseTypeName($"IStructuredBuffer<{parameterModel.Class.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>"));
}
