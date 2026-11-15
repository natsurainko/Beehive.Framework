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
                UsingDirective(ParseName("Beehive.Framework.Direct3D12.Rendering.Buffers")),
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

        ImmutableArray<RenderResourceModel> resizableResources = [];
        ImmutableArray<RenderResourceModel> uploadableResources = [];
        ImmutableArray<RenderResourceModel> disposalResources = [];
        if (!pipelineModel.Resources.IsEmpty)
        {
            members.AddRange(ResourceProperties(pipelineModel, 
                out resizableResources,
                out uploadableResources,
                out disposalResources));
            members.Add(InitializeResourcesOverrideMethod(pipelineModel, topologicalSort));
        }
        
        if (!updatablePassModels.IsEmpty) 
            members.Add(UpdateOverrideMethod(updatablePassModels));
        if (!uploadableResources.IsEmpty)
            members.Add(UploadResourcesMethod(uploadableResources));
        
        members.Add(ExecutePassesOverrideMethod(topologicalSort));
        
        if (!disposalResources.IsEmpty)
            members.Add(DisposeResourcesOverrideMethod(disposalResources));
        
        return [.. members];
    }

    private static PropertyDeclarationSyntax[] PassProperties(ImmutableArray<RenderPassNode> passNodes, Compilation compilation,
        out ImmutableArray<RenderPipelineModel.RenderPassReferenceModel> updatablePassModels)
    {
        List<RenderPipelineModel.RenderPassReferenceModel> updatablePasses = [];
        List<PropertyDeclarationSyntax> propertyDeclarations = [];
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

    private static PropertyDeclarationSyntax[] ResourceProperties(RenderPipelineModel pipelineModel,
        out ImmutableArray<RenderResourceModel> pipelineResizableResources,
        out ImmutableArray<RenderResourceModel> pipelineUploadableResources,
        out ImmutableArray<RenderResourceModel> pipelineDisposalResources)
    {
        List<PropertyDeclarationSyntax> properties = [];
        List<RenderResourceModel> resizableResources = [];
        List<RenderResourceModel> uploadableResources = [];
        List<RenderResourceModel> disposalResources = [];
        
        foreach (var resourceModel in pipelineModel.Resources.Values)
        {
            if (resourceModel is ConstantBufferModel constantBufferModel)
            {
                uploadableResources.Add(constantBufferModel);
                disposalResources.Add(constantBufferModel);
                string typeFullName = constantBufferModel.Class.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                
                properties.Add(
                    PropertyDeclaration(
                            ParseTypeName($"D3D12ConstantBuffer<{typeFullName}.D3D12.ConstantBufferWrapper, {typeFullName}.Layout>"),
                            constantBufferModel.Id)
                        .AddModifiers(Token(SyntaxKind.PublicKeyword))
                        .WithAccessorList(AccessorList(List([
                            AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                                .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                            AccessorDeclaration(SyntaxKind.SetAccessorDeclaration)
                                .AddModifiers(Token(SyntaxKind.PrivateKeyword))
                                .WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
                        ])))
                );
            }
            else if (resourceModel is StructuredBufferModel structuredBufferModel)
            {
                uploadableResources.Add(structuredBufferModel);
                disposalResources.Add(structuredBufferModel);
                string typeFullName = structuredBufferModel.Class.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                properties.Add(
                    PropertyDeclaration(
                            ParseTypeName($"D3D12StructuredBuffer<{typeFullName}.D3D12.StructuredBufferWrapper, {typeFullName}.Layout>"),
                            structuredBufferModel.Id)
                        .AddModifiers(Token(SyntaxKind.PublicKeyword))
                        .WithAccessorList(AccessorList(List([
                            AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                                .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)),
                            AccessorDeclaration(SyntaxKind.SetAccessorDeclaration)
                                .AddModifiers(Token(SyntaxKind.PrivateKeyword))
                                .WithSemicolonToken(Token(SyntaxKind.SemicolonToken))
                        ])))
                );
            }
        }
        
        pipelineResizableResources = [.. resizableResources];
        pipelineUploadableResources = [.. uploadableResources];
        pipelineDisposalResources = [.. disposalResources];
        return [.. properties];
    }

    private static MethodDeclarationSyntax InitializeResourcesOverrideMethod(RenderPipelineModel pipelineModel,
        ImmutableArray<RenderPassNode> passNodes)
    {
        List<StatementSyntax> statements = [];

        foreach (var resourceModel in pipelineModel.Resources.Values)
        {
            if (resourceModel is ConstantBufferModel constantBufferModel)
                statements.Add(ParseStatement($"{constantBufferModel.Id} = new((ID3D12Device*)_device, _frameCount);"));
            else if (resourceModel is StructuredBufferModel structuredBufferModel)
                statements.Add(ParseStatement($"{structuredBufferModel.Id} = new((ID3D12Device*)_device, {structuredBufferModel.Count}U);"));
        }

        foreach (var passNode in passNodes)
        {
            foreach (var bindingModel in passNode.Pass.Bindings.Values)
            {
                if (bindingModel.Resource != null)
                {
                    if (!pipelineModel.Resources.TryGetValue(bindingModel.Resource, out var resourceModel)) continue;
                    if (resourceModel is BackBufferModel) continue;
                    
                    statements.Add(ParseStatement($"{passNode.Id}.{bindingModel.Name} = {resourceModel.Id};"));
                    continue;
                }
                
                statements.Add(ParseStatement($"{passNode.Id}.{bindingModel.Name} = {bindingModel.SourcePass}.{bindingModel.Output};"));
            }
        }
        
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "InitializeResources")
            .AddModifiers(
                Token(SyntaxKind.ProtectedKeyword),
                Token(SyntaxKind.UnsafeKeyword),
                Token(SyntaxKind.OverrideKeyword)
            )
            .WithBody(Block(statements));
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

    private static MethodDeclarationSyntax UploadResourcesMethod(ImmutableArray<RenderResourceModel> uploadableResources)
    {
        List<StatementSyntax> statements = [];

        foreach (var resourceModel in uploadableResources)
        {
            if (resourceModel is ConstantBufferModel)
                statements.Add(ParseStatement($"{resourceModel.Id}.Upload(frameIndex);"));
            else if (resourceModel is StructuredBufferModel)
                statements.Add(ParseStatement($"{resourceModel.Id}.Upload(commandList, _stagingBufferPool);"));
        }
        
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "UploadResources")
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
    
    private static MethodDeclarationSyntax DisposeResourcesOverrideMethod(ImmutableArray<RenderResourceModel> disposalResources)
    {
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "DisposeResources")
            .AddModifiers(
                Token(SyntaxKind.ProtectedKeyword),
                Token(SyntaxKind.UnsafeKeyword),
                Token(SyntaxKind.OverrideKeyword)
            )
            .WithBody(Block(
                disposalResources.Select(resourceModel => ParseStatement($"{resourceModel.Id}.Dispose();"))
            ));
    }
}
