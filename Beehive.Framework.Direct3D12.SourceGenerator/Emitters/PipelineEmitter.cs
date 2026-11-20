using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Helpers;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PipelineEmitter
{
    private class PipelineEmitterContext
    {
        public bool ShouldGenerateMembers { get; }

        public ImmutableArray<RenderPassNode> SortedNodes { get; } = [];

        public ImmutableArray<RenderPassNode> UpdatableNodes { get; }
        
        public RenderPipelineModel Model { get; }
        
        public PipelineEmitterContext(RenderPipelineModel model, SourceProductionContext context, Compilation compilation)
        {
            DiagnosticsCollection diagnostics = new();
            
            var graph = RenderPipelineGraphBuilder.Build(model, diagnostics);
            var sorted = graph.TryTopologicalSort(diagnostics, out var topologicalSort);
            var valid = diagnostics.Diagnose(context);
            if (!sorted || !valid || topologicalSort.IsEmpty) return;

            Model = model;
            SortedNodes = topologicalSort;
            ShouldGenerateMembers = true;
            
            var updateInterface = compilation.GetTypeByMetadataName("Beehive.Framework.Runtime.IGameUpdate");
            UpdatableNodes = SortedNodes
                .Where(n => n.Pass.Definition.Class.IsInterfaceImplemented(updateInterface))
                .ToImmutableArray();
        }
    }
    
    public static FileGenerationNode Emit(RenderPipelineModel model, SourceProductionContext context, Compilation compilation)
    {
        PipelineEmitterContext emitterContext = new(model, context, compilation);
        
        return model.Class.GenPartialClassFile(b => b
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
                    expression: $"ActivatorUtilities.CreateInstance<{model.Class.GetQualifiedName()}.D3D12>(serviceProvider)",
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
            string fieldType = $"{node.Pass.Definition.Class.GetQualifiedName()}.D3D12";

            yield return FieldExpressionNode(node.Id.ToFieldName(), fieldType,
                expression: $"ActivatorUtilities.CreateInstance<{fieldType}>(serviceProvider)",
                keywords: ["private", "readonly"]);
        }
        
        yield return SpanLineNode();
        
        // 2. Pipeline Resources
        foreach (var resourceModel in context.Model.Resources.Values)
        {
            // Do not generate backend fields for BackBuffer
            if (resourceModel is BackBufferModel) continue;
            
            string fieldType = resourceModel switch
            {
                ConstantBufferModel constantBufferModel => GetConstantBufferType(constantBufferModel),
                StructuredBufferModel structuredBufferModel => GetStructuredBufferType(structuredBufferModel),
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
                // 1. Initialize Pipeline Resources
                foreach (var resourceModel in context.Model.Resources.Values)
                {
                    switch (resourceModel)
                    {
                        case ConstantBufferModel:
                            yield return LineNode(
                                $"{resourceModel.Id.ToFieldName()} = new ((ID3D12Device*)_device, _frameCount);");
                            break;
                        case StructuredBufferModel structuredBufferModel:
                            yield return LineNode(
                                $"{resourceModel.Id.ToFieldName()} = new ((ID3D12Device*)_device, {structuredBufferModel.Count});");
                            break;
                    }
                    // TODO: Create other pipeline resources
                }
                
                // 2. Initialize DescriptorHeapSet
                // TODO:
                yield return LineNode("_heapSet = new((ID3D12Device*)_device, rtvCount: _frameCount);");
            }

            yield return MethodNode("void InitializeResources()", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void UploadResources(ID3D12GraphicsCommandList5* commandList, uint frameIndex)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var resourceModel in context.Model.Resources.Values)
                {
                    if (resourceModel is ConstantBufferModel)
                        yield return LineNode($"{resourceModel.Id.ToFieldName()}.Upload(frameIndex);");
                    else if (resourceModel is StructuredBufferModel)
                        yield return LineNode($"{resourceModel.Id.ToFieldName()}.Upload(commandList, _stagingBufferPool);");
                }
            }
            
            yield return MethodNode("void UploadResources(ID3D12GraphicsCommandList5* commandList, uint frameIndex)", keywords)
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
                foreach (var resourceModel in context.Model.Resources.Values)
                {
                    if (resourceModel is BackBufferModel) continue;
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

        #region override void InitializePasses()
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var node in context.SortedNodes)
                {
                    string fieldName = node.Id.ToFieldName();
                    
                    foreach (var bindingModel in node.Pass.Bindings.Values)
                    {
                        if (bindingModel.Resource != null)
                        {
                            if (!context.Model.Resources.TryGetValue(bindingModel.Resource, out var resourceModel)) continue;
                            if (resourceModel is BackBufferModel) continue;

                            yield return LineNode($"{fieldName}.{bindingModel.Name} = {resourceModel.Id.ToFieldName()};");
                            continue;
                        }
                
                        yield return LineNode($"{fieldName}.{bindingModel.Name} = {bindingModel.SourcePass!.ToFieldName()}.{bindingModel.Output};");
                    }
                    
                    yield return LineNode($"{fieldName}.InitializePass(_graphicsDevice);");
                }
            }
            
            yield return MethodNode("void InitializePasses()", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void UpdatePasses(in GameUpdateTime gameUpdateTime)
        {
            yield return MethodNode("void UpdatePasses(in GameUpdateTime gameUpdateTime)", keywords)
                .AddLines(context.UpdatableNodes.Select(n =>
                    $"((IGameUpdate){n.Id.ToFieldName()}).Update(in gameUpdateTime);"
                ));
            yield return SpanLineNode();
        }
        #endregion

        #region override void ExecutePasses(ID3D12GraphicsCommandList5* commandList, CpuDescriptorHandle backBufferHandle)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var node in context.SortedNodes)
                {
                    string fieldName = node.Id.ToFieldName();
                    var hasBackBufferTarget = node.Pass.Definition.Targets.Any(target =>
                        node.Pass.Definition.Parameters.TryGetValue(target.Resource, out var parameter)
                        && parameter.ResourceType == RenderResourceType.BackBuffer);
                    
                    List<string> arguments = ["commandList", "_context"];
                    if (hasBackBufferTarget) arguments.Add("backBufferHandle");
                    
                    yield return LineNode($"{fieldName}.PrepareBeforeExecute({string.Join(", ", arguments)});");
                    yield return LineNode($"((IRenderPass){fieldName}).Execute(_context);");
                }
            }
            
            yield return MethodNode("void ExecutePasses(ID3D12GraphicsCommandList5* commandList, CpuDescriptorHandle backBufferHandle)", keywords)
                .AddNodes(Statements());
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
