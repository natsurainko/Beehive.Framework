using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Helpers;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PipelineEmitter
{
    public static CompilationUnitSyntax Emit(RenderPipelineModel pipelineModel, SourceProductionContext context, Compilation compilation)
    {
        var constructorParameters = ParameterList(SeparatedList([
            Parameter(Identifier("graphicsSurface"))
                .WithType(ParseTypeName("global::Beehive.Framework.Graphics.IGraphicsSurface")),
            Parameter(Identifier("renderer"))
                .WithType(ParseTypeName("global::Beehive.Framework.Rendering.IRenderer")),
            Parameter(Identifier("graphicsDevice"))
                .WithType(ParseTypeName("global::Beehive.Framework.Direct3D12.Graphics.D3D12GraphicsDevice")),
            Parameter(Identifier("serviceProvider"))
                .WithType(ParseTypeName("global::System.IServiceProvider"))
        ]));

        var baseType = PrimaryConstructorBaseType(
            ParseTypeName("global::Beehive.Framework.Direct3D12.Rendering.D3D12RenderPipeline"),
            ArgumentList(SeparatedList([
                Argument(IdentifierName("graphicsSurface")),
                Argument(IdentifierName("renderer")),
                Argument(IdentifierName("graphicsDevice"))
            ])));
        
        return PartialDeclarationForSymbol(pipelineModel.Class, c => c
            .AddMembers(
                ClassDeclaration("D3D12")
                    .AddModifiers(
                        Token(SyntaxKind.PublicKeyword),
                        Token(SyntaxKind.SealedKeyword))
                    .WithParameterList(constructorParameters)
                    .AddBaseListTypes(baseType)
                    .AddMembers(PipelineMembers(pipelineModel, context, compilation)),
                ProviderDeclaration(pipelineModel)
            ), c => c
            .AddMembers(ExtensionsDeclaration(pipelineModel))
            .AddUsings(
                UsingDirective(ParseName("Beehive.Framework.Hosting")),
                UsingDirective(ParseName("Beehive.Framework.Runtime")),
                UsingDirective(ParseName("Beehive.Framework.Rendering")),
                UsingDirective(ParseName("Microsoft.Extensions.DependencyInjection")),
                UsingDirective(ParseName("Microsoft.Extensions.DependencyInjection.Extensions")),
                UsingDirective(ParseName("Silk.NET.Direct3D12"))
            )
        );
    }

    private static ClassDeclarationSyntax ProviderDeclaration(RenderPipelineModel pipelineModel)
    {
        const string backendType = "global::Beehive.Framework.Graphics.GraphicsBackend";
        
        TypeSyntax className = IdentifierName($"{pipelineModel.Class
            .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.D3D12");

        var initializer = InvocationExpression(
            MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                ParseExpression("ActivatorUtilities"),
                GenericName(
                    Identifier("CreateInstance"),
                    TypeArgumentList(SingletonSeparatedList(className))
                )
            ),
            ArgumentList(
                SingletonSeparatedList(
                    Argument(IdentifierName("serviceProvider"))
                )
            )
        );
        
        return ClassDeclaration("D3D12Provider")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.SealedKeyword))
            .AddBaseListTypes(SimpleBaseType(ParseTypeName("IRenderPipelineProvider")))
            .WithParameterList(ParameterList(
                SingletonSeparatedList(Parameter(Identifier("serviceProvider"))
                    .WithType(ParseTypeName("global::System.IServiceProvider")))
            ))
            .AddMembers(
                PropertyPublicExpressionBody(
                    "GraphicsBackend",
                    ParseTypeName(backendType),
                    ParseExpression($"{backendType}.Direct3D12")
                ),
                MethodPublicExpressionBody(
                    "CreateRenderPipeline",
                    IdentifierName("IRenderPipeline"),
                    initializer
                )
            );
    }

    private static ClassDeclarationSyntax ExtensionsDeclaration(RenderPipelineModel pipelineModel)
    {
        var classType = $"{pipelineModel.Class.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.D3D12Provider";
        
        return ClassDeclaration("D3D12Extensions")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.StaticKeyword))
            .AddMembers(
                MethodDeclaration(ParseTypeName("GameApplicationBuilder"), "AddDirect3D12GeneratedPipeline")
                    .AddModifiers(
                        Token(SyntaxKind.PublicKeyword),
                        Token(SyntaxKind.StaticKeyword)
                    )
                    .AddParameterListParameters(
                        Parameter(Identifier("builder"))
                            .WithType(IdentifierName("GameApplicationBuilder"))
                            .AddModifiers(Token(SyntaxKind.ThisKeyword))
                    )
                    .WithBody(Block(
                        ParseStatement($"builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IRenderPipelineProvider, {classType}>());"),
                        ParseStatement("return builder;")
                    ))
            );
    }
    
    private static MemberDeclarationSyntax[] PipelineMembers(RenderPipelineModel pipelineModel,
        SourceProductionContext context, Compilation compilation)
    {
        List<MemberDeclarationSyntax> members = [];
        DiagnosticsCollection diagnostics = new();

        if (pipelineModel.Present == null)
        {
            // TODO: WARN
            return [];
        }

        var graph = RenderPipelineGraphBuilder.Build(pipelineModel, diagnostics);
        var sorted = graph.TryTopologicalSort(diagnostics, out var topologicalSort);
        var valid = diagnostics.Diagnose(context);
        if (!sorted || !valid || topologicalSort.IsEmpty) return [.. members];

        members.AddRange(PassProperties(topologicalSort, compilation, out var updatablePassModels));
        if (!updatablePassModels.IsEmpty) members.Add(UpdateOverrideMethod(updatablePassModels));
        members.Add(ExecutePassesOverrideMethod(topologicalSort));
        
        return [.. members];
    }

    private static PropertyDeclarationSyntax[] PassProperties(ImmutableArray<RenderPassNode> passNodes, Compilation compilation,
        out ImmutableArray<RenderPipelineModel.RenderPassReferenceModel> updatablePassModels)
    {
        var updatablePasses = new List<RenderPipelineModel.RenderPassReferenceModel>();
        var propertyDeclarations = new List<PropertyDeclarationSyntax>();
        var updateInterface = compilation.GetTypeByMetadataName("Beehive.Framework.Runtime.IGameUpdate");
        
        foreach (var passNode in passNodes)
        {
            if (passNode.Pass.Definition.Class.ImplementsInterface(updateInterface))
                updatablePasses.Add(passNode.Pass);
            
            propertyDeclarations.Add(PassProperty(passNode.Pass));
        }
        
        updatablePassModels = [.. updatablePasses];
        return [.. propertyDeclarations];
    }

    private static PropertyDeclarationSyntax PassProperty(RenderPipelineModel.RenderPassReferenceModel passReferenceModel)
    {
        TypeSyntax propertyType = IdentifierName($"{passReferenceModel.Definition.Class
            .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.D3D12");

        var initializer = InvocationExpression(
            MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                ParseExpression("ActivatorUtilities"),
                GenericName(
                    Identifier("CreateInstance"),
                    TypeArgumentList(SingletonSeparatedList(propertyType))
                )
            ),
            ArgumentList(
                SingletonSeparatedList(
                    Argument(IdentifierName("serviceProvider"))
                )
            )
        );

        return PropertyPublicGetOnly(passReferenceModel.Id, propertyType, initializer);
    }

    private static MethodDeclarationSyntax UpdateOverrideMethod(ImmutableArray<RenderPipelineModel.RenderPassReferenceModel> updatablePassModels)
    {
        var gameUpdateTimeParameter = Parameter(Identifier("gameUpdateTime"))
            .WithType(IdentifierName("GameUpdateTime"))
            .AddModifiers(Token(SyntaxKind.InKeyword));

        var statements = new List<StatementSyntax>();
        
        foreach (var passModel in updatablePassModels)
        {
            var argument = Argument(IdentifierName("gameUpdateTime"))
                .WithRefKindKeyword(Token(SyntaxKind.InKeyword));

            statements.Add(ExpressionStatement(
                InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        ParenthesizedExpression(
                            CastExpression(IdentifierName("IGameUpdate"), IdentifierName(passModel.Id))
                        ),
                        IdentifierName("Update")
                    ),
                    ArgumentList(SingletonSeparatedList(argument))
                )
            ));
        }
        
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "Update")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.OverrideKeyword)
            )
            .WithParameterList(ParameterList(SingletonSeparatedList(gameUpdateTimeParameter)))
            .WithBody(Block(statements));
    }

    private static MethodDeclarationSyntax ExecutePassesOverrideMethod(ImmutableArray<RenderPassNode> passNodes)
    {
        List<StatementSyntax> statements = [ ParseStatement("var backBufferHandle = _swapChainDescriptors[frameIndex].CpuHandle;") ];

        foreach (var passNode in passNodes)
        {
            var passDefinition = passNode.Pass.Definition;
            var hasBackBufferTarget = passDefinition.Targets.Any(target =>
                passDefinition.Parameters.TryGetValue(target.Resource, out var parameter)
                && parameter.ResourceType == RenderResourceType.BackBuffer);

            List<ArgumentSyntax> prepareTargetsBeforeExecuteArguments = [ Argument(IdentifierName("_context")) ];
            if (hasBackBufferTarget)
                prepareTargetsBeforeExecuteArguments.Add(Argument(IdentifierName("backBufferHandle")));
            
            statements.Add(ExpressionStatement(
                InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName(passNode.Id),
                        IdentifierName("PrepareTargetsBeforeExecute")
                    ),
                    ArgumentList(SeparatedList(prepareTargetsBeforeExecuteArguments))
                )
            ));
            
            statements.Add(ExpressionStatement(
                InvocationExpression(
                    MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        ParenthesizedExpression(
                            CastExpression(IdentifierName("IRenderPass"), IdentifierName(passNode.Id))
                        ),
                        IdentifierName("Execute")
                    ),
                    ArgumentList(SingletonSeparatedList(
                        Argument(IdentifierName("_context"))
                    ))
                )
            ));
        }
        
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "ExecutePasses")
            .AddModifiers(
                Token(SyntaxKind.ProtectedKeyword),
                Token(SyntaxKind.UnsafeKeyword),
                Token(SyntaxKind.OverrideKeyword)
            )
            .WithParameterList(ParameterList(
                SeparatedList( [
                    Parameter(Identifier("commandList"))
                        .WithType(IdentifierName("ID3D12GraphicsCommandList5*")),
                    Parameter(Identifier("frameIndex"))
                        .WithType(IdentifierName("uint"))
                ])
            ))
            .WithBody(Block(statements));
    }
}
