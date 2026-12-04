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
    [Flags]
    private enum BarrierState
    {
        Common = 0,
        RenderTarget = 1 << 0,
        DepthWrite = 1 << 1,
        PixelShaderResource = 1 << 2,
        NonPixelShaderResource = 1 << 3,
        UnorderedAccess = 1 << 4,
        VertexAndConstantBuffer = 1 << 5
    }

    private const BarrierState ShaderResourceStates =
        BarrierState.PixelShaderResource | BarrierState.NonPixelShaderResource;

    private sealed class BarrierResource(string key, string expression)
    {
        public string Key { get; } = key;
        public string Expression { get; } = expression;
    }

    private sealed class BarrierTransition(BarrierResource resource, BarrierState stateBefore, BarrierState stateAfter)
    {
        public BarrierResource Resource { get; } = resource;
        public BarrierState StateBefore { get; } = stateBefore;
        public BarrierState StateAfter { get; } = stateAfter;
    }

    private sealed class PassBarrierPlan(string passId, ImmutableArray<BarrierTransition> barriers)
    {
        public string PassId { get; } = passId;
        public ImmutableArray<BarrierTransition> Barriers { get; } = barriers;
    }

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

        /// <summary>Per pass instance: usage of the resources the pass creates itself.</summary>
        public ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>> PassResourceUsages { get; } =
            ImmutableDictionary<string, ImmutableDictionary<string, ResourceUsageFlags>>.Empty;

        /// <summary>Resource transitions issued before each pass, in execution order.</summary>
        public ImmutableArray<PassBarrierPlan> BarrierPlans { get; private set; } = [];

        /// <summary>
        /// Transitions after the last pass that move resources directly to the state their
        /// first use needs in the next frame.
        /// </summary>
        public ImmutableArray<BarrierTransition> RestoreBarriers { get; private set; } = [];

        /// <summary>
        /// Per pass instance: creation state of each local texture, matching its first use.
        /// </summary>
        public ImmutableDictionary<string, ImmutableDictionary<string, BarrierState>> PassInitialStates { get; private set; } =
            ImmutableDictionary<string, ImmutableDictionary<string, BarrierState>>.Empty;

        public int BarrierCount => BarrierPlans.Sum(plan => plan.Barriers.Length) + RestoreBarriers.Length;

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

            var graph = RenderPipelineGraphBuilder.Build(model, definitions);
            if (!graph.TryTopologicalSort(out var topologicalSort) || topologicalSort.IsEmpty) return;

            SortedNodes = topologicalSort;
            ShouldGenerateMembers = true;
            PassResourceUsages = graph.PassResourceUsages;

            (BarrierPlans, RestoreBarriers, PassInitialStates) = BuildBarrierPlans(definitions, SortedNodes, ResourcesById);
            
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

    private static (ImmutableArray<PassBarrierPlan> Plans, ImmutableArray<BarrierTransition> Restore,
        ImmutableDictionary<string, ImmutableDictionary<string, BarrierState>> InitialStates) BuildBarrierPlans(
        ImmutableDictionary<string, RenderPassModel> definitions,
        ImmutableArray<RenderPassNode> nodes,
        ImmutableDictionary<string, RenderResourceModel> resourcesById)
    {
        Dictionary<string, IReadOnlyDictionary<string, ResourceReference>> lookups = new(StringComparer.Ordinal);
        Dictionary<string, RenderPassInstanceModel> instances = new(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            lookups[node.Id] = ResourceReference.BuildLookup(definition);
            instances[node.Id] = node.Pass;
        }

        // Local resources exported through outputs are addressable by their output property.
        Dictionary<(string PassId, string ResourceName), string> exportedOutputs = new();

        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            foreach (var output in definition.Outputs.Items)
            {
                if (!lookups[node.Id].TryGetValue(output.Resource, out var reference)) continue;
                if (!reference.IsResource) continue;
                if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray)) continue;

                exportedOutputs[(node.Id, reference.Name)] = output.Name;
            }
        }

        Dictionary<string, BarrierResource?> owners = new(StringComparer.Ordinal);

        // Resolves a pass declaration to the resource that owns the underlying GPU resource.
        BarrierResource? ResolveOwner(string passId, string declarationName, HashSet<string> visited)
        {
            string cacheKey = $"{passId}/{declarationName}";
            if (owners.TryGetValue(cacheKey, out var cached)) return cached;
            if (!visited.Add(cacheKey)) return null;
            if (!definitions.TryGetValue(passId, out var definition)) return null;
            if (!lookups[passId].TryGetValue(declarationName, out var reference)) return null;

            BarrierResource? owner = null;

            if (reference.IsResource)
            {
                if (reference.Kind is ResourceKind.Texture2D or ResourceKind.Texture2DArray)
                {
                    // Only exported resources are addressable from the pipeline. A resource
                    // that is not exported references a member that is never generated, so
                    // the invariant violation surfaces as a compile error; the analyzer will
                    // require parameters that reference another pass to use exported outputs.
                    string expression = exportedOutputs.TryGetValue((passId, reference.Name), out string? outputName)
                        ? $"{passId.ToFieldName()}.{outputName}.GetResource()"
                        : $"{passId.ToFieldName()}.GetBarrierResource{reference.Name}().GetResource()";

                    owner = new BarrierResource($"pass:{passId}:{reference.Name}", expression);
                }
            }
            else if (instances.TryGetValue(passId, out var instance))
            {
                var binding = instance.Bindings.ResourceBindings.FirstOrDefault(item => item.Name == reference.Name);

                if (binding?.Resource is { } pipelineResource)
                {
                    if (resourcesById.TryGetValue(pipelineResource, out var resourceModel) &&
                        resourceModel is StructuredBufferResourceModel)
                    {
                        owner = new BarrierResource(
                            $"pipeline:{pipelineResource}",
                            $"{pipelineResource.ToFieldName()}.GetRenderBuffer().GetResource()");
                    }
                }
                else if (binding is { SourcePass: { } sourcePass, Output: { } output })
                {
                    var sourceDefinition = definitions[sourcePass];
                    var sourceOutput = sourceDefinition.Outputs.Items.FirstOrDefault(item => item.Name == output);

                    if (sourceOutput is not null)
                        owner = ResolveOwner(sourcePass, sourceOutput.Resource, visited);
                }
            }

            owners[cacheKey] = owner;
            return owner;
        }

        Dictionary<string, Dictionary<string, BarrierState>> passStates = new(StringComparer.Ordinal);
        Dictionary<string, BarrierResource> barrierResources = new(StringComparer.Ordinal);

        // Collects the states each pass requires for the resources it uses.
        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            var states = new Dictionary<string, BarrierState>(StringComparer.Ordinal);
            passStates[node.Id] = states;

            void AddState(BarrierResource? resource, BarrierState state)
            {
                if (resource is null) return;

                barrierResources[resource.Key] = resource;

                if (states.TryGetValue(resource.Key, out var existing))
                {
                    if (existing == state) return;

                    if ((existing & ShaderResourceStates) != 0 && (state & ShaderResourceStates) != 0)
                    {
                        states[resource.Key] = existing | state;
                        return;
                    }

                    throw new InvalidOperationException(
                        $"Pass '{node.Id}' uses resource '{resource.Key}' in conflicting states {existing} and {state}.");
                }

                states[resource.Key] = state;
            }

            foreach (var target in definition.Targets.Items)
            {
                AddState(
                    ResolveOwner(node.Id, target.Resource, []),
                    target is ColorTargetModel ? BarrierState.RenderTarget : BarrierState.DepthWrite);
            }

            foreach (var stage in definition.Shaders.Items)
            {
                if (stage.Bindings is null) continue;

                foreach (var binding in stage.Bindings.Items)
                {
                    BarrierState state = binding.BindingType switch
                    {
                        ShaderBindingType.ConstantBuffer => BarrierState.VertexAndConstantBuffer,
                        ShaderBindingType.ShaderResource => stage.Stage == ShaderStage.Pixel
                            ? BarrierState.PixelShaderResource
                            : BarrierState.NonPixelShaderResource,
                        ShaderBindingType.UnorderedAccess => BarrierState.UnorderedAccess,
                        _ => BarrierState.Common
                    };

                    if (state == BarrierState.Common) continue;

                    AddState(ResolveOwner(node.Id, binding.Resource, []), state);
                }
            }
        }

        // The state of the first use of each resource; the frame ends by returning to it,
        // so the next frame starts in the state its first pass needs.
        Dictionary<string, BarrierState> firstStates = new(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!passStates.TryGetValue(node.Id, out var states)) continue;

            foreach (var pair in states)
            {
                if (!firstStates.ContainsKey(pair.Key))
                    firstStates[pair.Key] = pair.Value;
            }
        }

        // Builds the per-pass transition slices and the final slice that prepares the next frame.
        Dictionary<string, BarrierState> currentStates = new(StringComparer.Ordinal);
        List<PassBarrierPlan> plans = [];
        List<BarrierTransition> restore = [];

        foreach (var node in nodes)
        {
            List<BarrierTransition> transitions = [];

            if (passStates.TryGetValue(node.Id, out var states))
            {
                foreach (var pair in states)
                {
                    if (!barrierResources.TryGetValue(pair.Key, out var resource)) continue;

                    BarrierState stateBefore = currentStates.TryGetValue(pair.Key, out var value)
                        ? value
                        : BarrierState.Common;

                    if (stateBefore == pair.Value) continue;

                    // D3D12 implicitly promotes resources from COMMON on first use.
                    if (stateBefore != BarrierState.Common)
                        transitions.Add(new BarrierTransition(resource, stateBefore, pair.Value));

                    currentStates[pair.Key] = pair.Value;
                }
            }

            plans.Add(new PassBarrierPlan(node.Id, [.. transitions]));
        }

        foreach (var pair in currentStates)
        {
            if (!barrierResources.TryGetValue(pair.Key, out var resource)) continue;

            BarrierState nextState = firstStates.TryGetValue(pair.Key, out var firstState)
                ? firstState
                : BarrierState.Common;

            if (pair.Value == nextState) continue;

            restore.Add(new BarrierTransition(resource, pair.Value, nextState));
        }

        // Local textures are created directly in the state their first use requires, so the
        // first use (including clears, which are not implicitly promoted) is valid.
        var initialStates = ImmutableDictionary.CreateBuilder<string, ImmutableDictionary<string, BarrierState>>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            var passStatesBuilder = ImmutableDictionary.CreateBuilder<string, BarrierState>(StringComparer.Ordinal);

            foreach (var resource in definition.Resources.Items)
            {
                if (resource is not (Texture2DResourceModel or Texture2DArrayResourceModel)) continue;

                BarrierState state = firstStates.TryGetValue($"pass:{node.Id}:{resource.Id}", out var firstState)
                    ? firstState
                    : BarrierState.Common;

                passStatesBuilder[resource.Id] = state;
            }

            initialStates[node.Id] = passStatesBuilder.ToImmutable();
        }

        return ([.. plans], [.. restore], initialStates.ToImmutable());
    }

    private static string FormatBarrierState(BarrierState state)
    {
        if (state == BarrierState.Common)
            return "ResourceStates.Common";

        List<string> parts = [];

        if ((state & BarrierState.RenderTarget) != 0) parts.Add("ResourceStates.RenderTarget");
        if ((state & BarrierState.DepthWrite) != 0) parts.Add("ResourceStates.DepthWrite");
        if ((state & BarrierState.PixelShaderResource) != 0) parts.Add("ResourceStates.PixelShaderResource");
        if ((state & BarrierState.NonPixelShaderResource) != 0) parts.Add("ResourceStates.NonPixelShaderResource");
        if ((state & BarrierState.UnorderedAccess) != 0) parts.Add("ResourceStates.UnorderedAccess");
        if ((state & BarrierState.VertexAndConstantBuffer) != 0) parts.Add("ResourceStates.VertexAndConstantBuffer");

        return string.Join(" | ", parts);
    }

    private static string BuildBarrierAssignment(int index, BarrierTransition transition) =>
        $"_passBarriers[{index}] = D3D12ResourceBarrier.Transition({transition.Resource.Expression}, " +
        $"{FormatBarrierState(transition.StateBefore)}, {FormatBarrierState(transition.StateAfter)});";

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
                "System.Collections.Generic",
                "System.Runtime.InteropServices",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Hosting",
                "Beehive.Framework.Runtime",
                "Beehive.Framework.Rendering",
                "Beehive.Framework.Direct3D12.Graphics",
                "Beehive.Framework.Direct3D12.Helpers",
                "Beehive.Framework.Direct3D12.Rendering",
                "Beehive.Framework.Direct3D12.Rendering.Buffers",
                "Microsoft.Extensions.DependencyInjection",
                "Microsoft.Extensions.DependencyInjection.Extensions",
                "Silk.NET.Direct3D12",
                "Silk.NET.Maths"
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

        // 2. Resource usages of each pass instance, consumed when the pass creates its resources.
        foreach (var node in context.SortedNodes)
        {
            var usages = context.PassResourceUsages.TryGetValue(node.Id, out var passUsages)
                ? passUsages
                : ImmutableDictionary<string, ResourceUsageFlags>.Empty;

            string entries = string.Join(", ",
                context.Definitions[node.Id].Resources.Items
                    .Where(resource => resource is Texture2DResourceModel or Texture2DArrayResourceModel)
                    .Select(resource =>
                    {
                        ResourceUsageFlags usage = usages.TryGetValue(resource.Id, out var value)
                            ? value
                            : ResourceUsageFlags.None;
                        return $"[\"{resource.Id}\"] = {FormatUsage(usage)}";
                    }));

            string expression = entries.Length == 0
                ? "new Dictionary<string, D3D12GraphicsResourceUsage>()"
                : $"new Dictionary<string, D3D12GraphicsResourceUsage> {{ {entries} }}";

            yield return FieldExpressionNode($"{node.Id.ToFieldName()}ResourceUsages",
                "IReadOnlyDictionary<string, D3D12GraphicsResourceUsage>",
                expression,
                keywords: ["private", "static", "readonly"]);

            // Creation state of each local texture, matching the state of its first use.
            var initialStates = context.PassInitialStates.TryGetValue(node.Id, out var passInitialStates)
                ? passInitialStates
                : ImmutableDictionary<string, BarrierState>.Empty;

            string stateEntries = string.Join(", ",
                context.Definitions[node.Id].Resources.Items
                    .Where(resource => resource is Texture2DResourceModel or Texture2DArrayResourceModel)
                    .Select(resource =>
                    {
                        BarrierState state = initialStates.TryGetValue(resource.Id, out var value)
                            ? value
                            : BarrierState.Common;
                        return $"[\"{resource.Id}\"] = {FormatBarrierState(state)}";
                    }));

            string stateExpression = stateEntries.Length == 0
                ? "new Dictionary<string, ResourceStates>()"
                : $"new Dictionary<string, ResourceStates> {{ {stateEntries} }}";

            yield return FieldExpressionNode($"{node.Id.ToFieldName()}ResourceInitialStates",
                "IReadOnlyDictionary<string, ResourceStates>",
                stateExpression,
                keywords: ["private", "static", "readonly"]);
        }

        yield return SpanLineNode();

        // 3. Per-pass resource barriers, contiguously grouped per pass.
        if (context.BarrierCount > 0)
        {
            yield return FieldNode("_passBarriers", "ResourceBarrier*", keywords: "private");
            yield return SpanLineNode();
        }

        // 4. Pipeline Resources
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

    private static IEnumerable<string> BuildPassBindingLines(PipelineEmitterContext context, RenderPassNode node)
    {
        string fieldName = node.Id.ToFieldName();

        foreach (var bindingModel in node.Pass.Bindings.ResourceBindings)
        {
            if (bindingModel.Resource is not null)
            {
                if (!context.ResourcesById.TryGetValue(bindingModel.Resource, out var resourceModel)) continue;
                if (resourceModel is BackBufferResourceModel) continue;

                yield return $"{fieldName}.{bindingModel.Name} = {resourceModel.Id.ToFieldName()};";
                continue;
            }

            yield return $"{fieldName}.{bindingModel.Name} = {bindingModel.SourcePass!.ToFieldName()}.{bindingModel.Output};";
        }
    }

    private static string FormatUsage(ResourceUsageFlags usage)
    {
        if (usage == ResourceUsageFlags.None)
            return "D3D12GraphicsResourceUsage.None";

        List<string> parts = [];

        if ((usage & ResourceUsageFlags.ShaderResource) != 0)
            parts.Add("D3D12GraphicsResourceUsage.ShaderResource");
        if ((usage & ResourceUsageFlags.UnorderedAccess) != 0)
            parts.Add("D3D12GraphicsResourceUsage.UnorderedAccess");
        if ((usage & ResourceUsageFlags.RenderTarget) != 0)
            parts.Add("D3D12GraphicsResourceUsage.RenderTarget");
        if ((usage & ResourceUsageFlags.DepthStencil) != 0)
            parts.Add("D3D12GraphicsResourceUsage.DepthStencil");
        if ((usage & ResourceUsageFlags.Present) != 0)
            parts.Add("D3D12GraphicsResourceUsage.Present");

        return string.Join(" | ", parts);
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
                {
                    // Accumulated descriptor counts of all pass instances: CbvSrvUav, Sampler, Rtv, Dsv.
                    yield return LineNode("Vector4D<uint> descriptorsCount = Vector4D<uint>.Zero;");

                    foreach (var node in context.SortedNodes)
                    {
                        yield return LineNode(
                            $"descriptorsCount += {context.Definitions[node.Id].Class.GetQualifiedTypeName()}.D3D12.DescriptorsCount;");
                    }

                    yield return LineNode("_heapSet = new((ID3D12Device*)_device, " +
                                          "cbvSrvUavCount: descriptorsCount.X, " +
                                          "samplerCount: descriptorsCount.Y, " +
                                          "rtvCount: frameCount + descriptorsCount.Z, " +
                                          "dsvCount: descriptorsCount.W);");
                }
            }

            yield return MethodNode("void InitializeResources()", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region void InitializeBarriers()
        if (context.BarrierCount > 0)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                yield return LineNode("NativeMemory.Free(_passBarriers);");
                yield return LineNode($"_passBarriers = (ResourceBarrier*)NativeMemory.Alloc((nuint)({context.BarrierCount} * sizeof(ResourceBarrier)));");

                int index = 0;
                foreach (var transition in context.BarrierPlans.SelectMany(plan => plan.Barriers).Concat(context.RestoreBarriers))
                    yield return LineNode(BuildBarrierAssignment(index++, transition));
            }

            yield return MethodNode("void InitializeBarriers()", "private")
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
                yield return LineNode("var frameSize = _swapChain.GetFrameSize();");
                yield return SpanLineNode();

                foreach (var node in context.SortedNodes)
                {
                    string fieldName = node.Id.ToFieldName();

                    foreach (string line in BuildPassBindingLines(context, node))
                        yield return LineNode(line);

                    yield return LineNode($"{fieldName}.InitializePass(_graphicsDevice, _heapSet, resourceFactory, {fieldName}ResourceUsages, {fieldName}ResourceInitialStates, frameSize);");
                }

                // Pass resources exist now, so the barrier targets can be resolved.
                if (context.BarrierCount > 0)
                    yield return LineNode("InitializeBarriers();");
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
                int barrierOffset = 0;

                for (int i = 0; i < context.SortedNodes.Length; i++)
                {
                    var node = context.SortedNodes[i];

                    // Barriers of a pass are contiguous, so each boundary issues one call.
                    if (i < context.BarrierPlans.Length && context.BarrierPlans[i].Barriers.Length > 0)
                    {
                        int barrierCount = context.BarrierPlans[i].Barriers.Length;

                        yield return LineNode($"_cmd->ResourceBarrier({barrierCount}, _passBarriers + {barrierOffset});");
                        barrierOffset += barrierCount;
                    }

                    string fieldName = node.Id.ToFieldName();
                    var definition = context.Definitions[node.Id];
                    var backBufferName = definition.Parameters.BackBuffer?.Name;
                    var hasBackBufferTarget = backBufferName is not null &&
                        definition.Targets.Items.Any(target => target.Resource == backBufferName);

                    List<string> arguments = ["_cmd"];
                    if (hasBackBufferTarget) arguments.Add("frameContext.BackBufferHandle");

                    yield return LineNode($"{fieldName}.ExecutePass({string.Join(", ", arguments)});");
                }

                if (context.RestoreBarriers.Length > 0)
                    yield return LineNode($"_cmd->ResourceBarrier({context.RestoreBarriers.Length}, _passBarriers + {barrierOffset});");
            }
            
            yield return MethodNode("void ExecutePasses(ref readonly FrameContext frameContext)", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void ResizePasses(uint width, uint height)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var node in context.SortedNodes)
                {
                    string fieldName = node.Id.ToFieldName();

                    // Resources may be recreated by their owning pass, so downstream
                    // bindings must be refreshed before the pass recreates its views.
                    foreach (string line in BuildPassBindingLines(context, node))
                        yield return LineNode(line);

                    yield return LineNode($"{fieldName}.ResizePass(_graphicsDevice, _heapSet, width, height);");
                }

                // Recreated resources have new addresses; refresh the barrier targets.
                if (context.BarrierCount > 0)
                    yield return LineNode("InitializeBarriers();");
            }

            yield return MethodNode("void ResizePasses(uint width, uint height)", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region override void DisposePasses()
        {
            IEnumerable<IGenerationNode> Statements()
            {
                if (context.BarrierCount > 0)
                {
                    yield return LineNode("NativeMemory.Free(_passBarriers);");
                    yield return LineNode("_passBarriers = null;");
                    yield return SpanLineNode();
                }

                foreach (var node in context.SortedNodes)
                    yield return LineNode($"{node.Id.ToFieldName()}.DisposePass();");
            }

            yield return MethodNode("void DisposePasses()", keywords)
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion
        
        #endregion
    }
}
