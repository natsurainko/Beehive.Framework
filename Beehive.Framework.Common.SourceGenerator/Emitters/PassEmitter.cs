using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Common.SourceGenerator.Emitters;

public static class PassEmitter
{
    public static CompilationUnitSyntax Emit(RenderPassModel passModel)
    {
        List<MemberDeclarationSyntax> commonMembers = [];
        
        if (passModel.Targets.Length > 0)
            commonMembers.Add(TargetConstantFields(passModel));

        return PartialDeclarationForSymbol(passModel.Class, c => c
            .AddMembers([..commonMembers])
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
}
