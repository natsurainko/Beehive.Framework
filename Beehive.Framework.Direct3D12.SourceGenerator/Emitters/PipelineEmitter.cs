using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PipelineEmitter
{
    private class PipelineEmitterContext
    {
        private readonly HashSet<string> _directUpdatePasses = new(StringComparer.Ordinal);
        
        public bool ShouldGenerateMembers { get; }

        public ImmutableArray<RenderPassNode> SortedNodes { get; } = [];

        public ImmutableArray<RenderPassNode> UpdatableNodes { get; } = [];
        
        public RenderPipelineModel Model { get; }
        
        public INamedTypeSymbol Class { get; }

        public ImmutableDictionary<string, RenderPassModel> Definitions { get; }

        public ImmutableDictionary<string, RenderResourceModel> ResourcesById { get; }

        public bool CanCallUpdateDirectly(string passId) => _directUpdatePasses.Contains(passId);

        public PipelineEmitterContext(
            RenderPipelineModel model,
            ImmutableDictionary<string, RenderPassModel> definitions,
            GeneratorRunningContext runningContext)
        {
            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            Definitions = definitions;
            ResourcesById = model.Resources.Items
                .ToImmutableDictionary(resource => resource.Id, resource => resource, StringComparer.Ordinal);

            var graph = RenderPipelineGraphBuilder.Build(model);
            if (!graph.TryTopologicalSort(out var topologicalSort) || topologicalSort.IsEmpty) return;

            SortedNodes = topologicalSort;
            ShouldGenerateMembers = true;
            
            var updateInterface = runningContext.GetSymbol("Beehive.Framework.Runtime.IGameUpdate");
            UpdatableNodes = SortedNodes
                .Where(node =>
                {
                    var definition = Definitions[node.Id];
                    var definitionClass = runningContext.GetSymbol(definition.Class);
                    return definitionClass.IsInterfaceImplemented(updateInterface);
                })
                .ToImmutableArray();

            var updateMethod = updateInterface.GetMembers("Update").OfType<IMethodSymbol>().FirstOrDefault();
            foreach (var node in UpdatableNodes)
            {
                var definitionClass = runningContext.GetSymbol(Definitions[node.Id].Class);
                if (definitionClass.IsPublicImplicitImplementation(updateMethod))
                    _directUpdatePasses.Add(node.Id);
            }
        }
    }
    
    public static FileGenerationNode Emit(
        RenderPipelineModel model,
        ImmutableDictionary<string, RenderPassModel> definitions,
        GeneratorRunningContext runningContext)
    {
        PipelineEmitterContext emitterContext = new(model, definitions, runningContext);
        
        return emitterContext.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode("D3D12(IGraphicsSurface graphicsSurface, IRenderer renderer, D3D12GraphicsDevice graphicsDevice, IServiceProvider serviceProvider)" +
                              " : D3D12RenderPipeline(graphicsSurface, renderer, graphicsDevice)", keywords: ["public", "sealed", "unsafe"])
                        .AddNodes(Fields(emitterContext))
                        .AddSpanLine()
                        .AddNodes(Methods(emitterContext))
                )
                .AddSpanLine()
                .AddNode(ProviderClass(model))
            )
            .AddSpanLine()
            .AddNode(ExtensionsClass(model))
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Hosting",
                "Beehive.Framework.Runtime",
                "Beehive.Framework.Rendering",
                "Beehive.Framework.Direct3D12.Graphics",
                "Beehive.Framework.Direct3D12.Rendering",
                "Beehive.Framework.Direct3D12.Rendering.Buffers",
                "Microsoft.Extensions.DependencyInjection",
                "Microsoft.Extensions.DependencyInjection.Extensions",
                "Silk.NET.Direct3D12"
            );
    }

    private static BlockGenerationNode ProviderClass(RenderPipelineModel model)
    {
        return ClassNode("D3D12Provider(IServiceProvider serviceProvider) : IRenderPipelineProvider", keywords: ["public", "sealed"])
            .AddNodes(
                PropertyExpressionNode("GraphicsBackend", "GraphicsBackend",
                    expression: "GraphicsBackend.Direct3D12",
                    keywords: "public"
                ),
                MethodExpressionNode("IRenderPipeline CreateRenderPipeline()",
                    expression: $"ActivatorUtilities.CreateInstance<{model.Class.GetQualifiedTypeName()}.D3D12>(serviceProvider)",
                    keywords: "public"
                )
            );
    }

    private static BlockGenerationNode ExtensionsClass(RenderPipelineModel model)
    {
        return ClassNode("D3D12Extensions", keywords: ["public", "static"])
            .AddNode(
                MethodNode("GameApplicationBuilder AddDirect3D12GeneratedPipeline(this GameApplicationBuilder builder)",
                        keywords: ["public", "static"])
                    .AddLines(
                        $"builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IRenderPipelineProvider, {GetPipelineProviderType(model)}>());",
                        "return builder;"
                    )
            );
    }

    private static IEnumerable<IGenerationNode> Fields(PipelineEmitterContext context)
    {
        if (!context.ShouldGenerateMembers) yield break;
        
        // 1. Declared Render Passes
        foreach (var node in context.SortedNodes)
        {
            string fieldType = $"{context.Definitions[node.Id].Class.GetQualifiedTypeName()}.D3D12";

            yield return FieldExpressionNode(node.Id.ToFieldName(), fieldType,
                expression: $"ActivatorUtilities.CreateInstance<{fieldType}>(serviceProvider)",
                keywords: ["private", "readonly"]);
        }
        
        yield return SpanLineNode();
        
        // 2. Pipeline Resources
        foreach (var resourceModel in context.Model.Resources.Items)
        {
            // Do not generate backend fields for BackBuffer
            if (resourceModel is BackBufferResourceModel) continue;
            
            string fieldType = resourceModel switch
            {
                ConstantBufferResourceModel constantBufferModel => GetConstantBufferType(constantBufferModel),
                StructuredBufferResourceModel structuredBufferModel => GetStructuredBufferType(structuredBufferModel),
                _ => "object"
            };

            yield return FieldNode(resourceModel.Id.ToFieldName(), fieldType, "private");
        }
    }

    private static IEnumerable<IGenerationNode> Methods(PipelineEmitterContext context)
    {
        if (!context.ShouldGenerateMembers) yield break;
        string[] keywords = ["protected", "override"];

        #region Resources Methods

        #region override void InitializeResources()
        {
            IEnumerable<IGenerationNode> Statements()
            {
                yield return LineNode("uint frameCount = (uint)_frameContexts.Length;");
                
                // 1. Initialize Pipeline Resources
                foreach (var resourceModel in context.Model.Resources.Items)
                {
                    switch (resourceModel)
                    {
                        case ConstantBufferResourceModel:
                            yield return LineNode(
                                $"{resourceModel.Id.ToFieldName()} = new((ID3D12Device*)_device, frameCount);");
                            break;
                        case StructuredBufferResourceModel structuredBufferModel:
                            yield return LineNode(
                                $"{resourceModel.Id.ToFieldName()} = new((ID3D12Device*)_device, {structuredBufferModel.Count});");
                            break;
                    }
                    // TODO: Create other pipeline resources
                }
                
                // 2. Initialize DescriptorHeapSet
                // TODO:
                yield return LineNode("_heapSet = new((ID3D12Device*)_device, rtvCount: frameCount);");
            }

            yield return MethodNode("void InitializeResources()", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void UploadResources(ref readonly FrameContext frameContext)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var resourceModel in context.Model.Resources.Items)
                {
                    if (resourceModel is ConstantBufferResourceModel)
                        yield return LineNode($"{resourceModel.Id.ToFieldName()}.Upload(frameContext.FrameIndex);");
                    else if (resourceModel is StructuredBufferResourceModel)
                        yield return LineNode($"{resourceModel.Id.ToFieldName()}.Upload(_cmd, _stagingBufferPool);");
                }
            }
            
            yield return MethodNode("void UploadResources(ref readonly FrameContext frameContext)", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        // TODO:
        #region override void ResizeResources(uint width, uint height)
        {
            
        }
        #endregion

        #region override void DisposeResources()
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var resourceModel in context.Model.Resources.Items)
                {
                    if (resourceModel is BackBufferResourceModel) continue;
                    yield return LineNode($"{resourceModel.Id.ToFieldName()}.Dispose();");
                }
            }
            
            yield return MethodNode("void DisposeResources()", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #endregion

        #region Passes Methods

        #region override void InitializePasses(D3D12GraphicsResourceFactory resourceFactory)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var node in context.SortedNodes)
                {
                    string fieldName = node.Id.ToFieldName();
                    
                    foreach (var bindingModel in node.Pass.Bindings.ResourceBindings)
                    {
                        if (bindingModel.Resource is not null)
                        {
                            if (!context.ResourcesById.TryGetValue(bindingModel.Resource, out var resourceModel)) continue;
                            if (resourceModel is BackBufferResourceModel) continue;

                            yield return LineNode($"{fieldName}.{bindingModel.Name} = {resourceModel.Id.ToFieldName()};");
                            continue;
                        }
                
                        yield return LineNode($"{fieldName}.{bindingModel.Name} = {bindingModel.SourcePass!.ToFieldName()}.{bindingModel.Output};");
                    }
                    
                    yield return LineNode($"{fieldName}.InitializePass(_graphicsDevice, _heapSet, resourceFactory);");
                }
            }
            
            yield return MethodNode("void InitializePasses(D3D12GraphicsResourceFactory resourceFactory)", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void UpdatePasses(in GameUpdateTime gameUpdateTime)
        {
            yield return MethodNode("void UpdatePasses(in GameUpdateTime gameUpdateTime)", keywords)
                .AddLines(context.UpdatableNodes.Select(n => context.CanCallUpdateDirectly(n.Id)
                    ? $"{n.Id.ToFieldName()}.Update(in gameUpdateTime);"
                    : $"((IGameUpdate){n.Id.ToFieldName()}).Update(in gameUpdateTime);"
                ));
            yield return SpanLineNode();
        }
        #endregion

        #region override void ExecutePasses(ref readonly FrameContext frameContext)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var node in context.SortedNodes)
                {
                    string fieldName = node.Id.ToFieldName();
                    var definition = context.Definitions[node.Id];
                    var backBufferName = definition.Parameters.BackBuffer?.Name;
                    var hasBackBufferTarget = backBufferName is not null &&
                        definition.Targets.Items.Any(target => target.Resource == backBufferName);
                    
                    List<string> arguments = ["_cmd"];
                    if (hasBackBufferTarget) arguments.Add("frameContext.BackBufferHandle");
                    
                    yield return LineNode($"{fieldName}.ExecutePass({string.Join(", ", arguments)});");
                }
            }
            
            yield return MethodNode("void ExecutePasses(ref readonly FrameContext frameContext)", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void ResizePasses(uint width, uint height)
        {
            yield return MethodNode("void ResizePasses(uint width, uint height)", keywords)
                .AddLines(context.SortedNodes.Select(n =>
                    $"{n.Id.ToFieldName()}.ResizePass(width, height);"
                ));
            yield return SpanLineNode();
        }
        #endregion

        #region override void DisposePasses()
        {
            yield return MethodNode("void DisposePasses()", keywords)
                .AddLines(context.SortedNodes.Select(n =>
                    $"{n.Id.ToFieldName()}.DisposePass();"
                ));
            yield return SpanLineNode();
        }
        #endregion
        
        #endregion
    }
}
