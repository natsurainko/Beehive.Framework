using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Common.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PassEmitter
{
    public static CompilationUnitSyntax Emit(RenderPassModel passModel)
    {
        List<MemberDeclarationSyntax> commonMembers = []; // TODO: Move it to a shared generator
        List<MemberDeclarationSyntax> backendMembers = [];

        if (passModel.Targets.Length > 0)
        {
            commonMembers.Add(TargetConstantFields(passModel/*, out var targetsToSlot*/));
            backendMembers.Add(FieldPrivateReadonlyArray("_targetHandles", ParseTypeName("CpuDescriptorHandle"), passModel.Targets.Length));
            backendMembers.Add(PrepareTargetsBeforeExecuteMethod(passModel));
        }
        
        return PartialDeclarationForSymbol(passModel.Class, c => c
            .AddMembers(
                ClassDeclaration("D3D12")
                    .AddModifiers(
                        Token(SyntaxKind.PublicKeyword),
                        Token(SyntaxKind.SealedKeyword)
                    )
                    .WithForwardedBaseConstructor(passModel.Class.InstanceConstructors.Single())
                    .AddMembers([..backendMembers])
            )
            .AddMembers([..commonMembers]), c => c
            .AddUsings(
                UsingDirective(ParseName("Beehive.Framework.Direct3D12.Rendering")),
                UsingDirective(ParseName("Silk.NET.Direct3D12"))
            )
        );
    }
    
    private static ClassDeclarationSyntax TargetConstantFields(RenderPassModel passModel/*, 
        out ImmutableDictionary<RenderPassModel.RenderTargetModel, uint> targetsToSlot*/)
    {
        var classDeclaration = ClassDeclaration("Targets")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.StaticKeyword)
            );

        uint slot = 0;
        // var builder = ImmutableDictionary.CreateBuilder<RenderPassModel.RenderTargetModel, uint>();
        var fields = new List<FieldDeclarationSyntax>();
        foreach (var targetModel in passModel.Targets)
        {
            uint currentSlot = slot++;
            // builder.Add(targetModel, currentSlot);
            fields.Add(FieldPublicConstantUInt(targetModel.Resource, currentSlot));
        }

        // targetsToSlot = builder.ToImmutable();
        return classDeclaration.AddMembers([.. fields]);
    }
    
    private static MethodDeclarationSyntax PrepareTargetsBeforeExecuteMethod(RenderPassModel passModel)
    {
        // BackBuffer always appears only within Parameters.
        var backBufferTarget = passModel.Targets.FirstOrDefault(target =>
            passModel.Parameters.TryGetValue(target.Resource, out var parameter)
            && parameter.ResourceType == RenderResourceType.BackBuffer);

        var method = MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "PrepareTargetsBeforeExecute")
            .AddModifiers(Token(SyntaxKind.PublicKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("context"))
                    .WithType(IdentifierName("D3D12RenderPassContext"))
            );
        
        if (backBufferTarget is null)
            return method.WithBody(Block(ParseStatement("context.SetTargets(_targetHandles);")));

        return method
            .AddParameterListParameters(
                Parameter(Identifier("backBufferHandle"))
                    .WithType(IdentifierName("CpuDescriptorHandle"))
            )
            .WithBody(Block(
                ParseStatement( $"_targetHandles[Targets.{backBufferTarget.Resource}] = backBufferHandle;"),
                ParseStatement("context.SetTargets(_targetHandles);")
            ));
    }
}
