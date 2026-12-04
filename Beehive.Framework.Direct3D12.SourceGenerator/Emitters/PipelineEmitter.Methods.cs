using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PipelineEmitter
{
    private static IEnumerable<IGenerationNode> Methods(PipelineEmitterContext context)
    {
        if (!context.ShouldGenerateMembers) yield break;

        yield return InitializeResourcesMethod(context);
        yield return EmptyLineNode();

        if (context.BarrierCount > 0)
        {
            yield return InitializeBarriersMethod(context);
            yield return EmptyLineNode();
        }

        yield return UploadResourcesMethod(context);
        yield return EmptyLineNode();

        List<TextureResourceModel> resizableTextures =
            [.. context.Model.Resources.Items.OfType<TextureResourceModel>().Where(ShouldResizeTexture)];

        if (resizableTextures.Count > 0)
        {
            yield return ResizeResourcesMethod(context, resizableTextures);
            yield return EmptyLineNode();
        }

        yield return DisposeResourcesMethod(context);
        yield return EmptyLineNode();

        yield return InitializePassesMethod(context);
        yield return EmptyLineNode();

        yield return UpdatePassesMethod(context);
        yield return EmptyLineNode();

        yield return ExecutePassesMethod(context);
        yield return EmptyLineNode();

        yield return ResizePassesMethod(context);
        yield return EmptyLineNode();

        yield return DisposePassesMethod(context);
    }

    // 1. override void InitializeResources()
    private static BlockGenerationNode InitializeResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializeResources()", "protected", "override");

        method.AddLine("uint frameCount = (uint)_frameContexts.Length;");

        if (context.Model.Resources.Items.OfType<TextureResourceModel>()
            .Any(texture => texture.Width is null || texture.Height is null))
        {
            method.AddLine("Vector2D<uint> frameSize = _swapChain.GetFrameSize();");
        }

        method.AddNodes(InitializePipelineResourceStatements(context));
        method.AddNodes(InitializeDescriptorHeapStatements(context));

        return method;
    }

    // 1.1 Initialize Pipeline Resources
    private static IEnumerable<IGenerationNode> InitializePipelineResourceStatements(PipelineEmitterContext context)
    {
        foreach (var resourceModel in context.Model.Resources.Items)
        {
            switch (resourceModel)
            {
                case ConstantBufferResourceModel:
                    yield return LineNode($"{resourceModel.Id.ToFieldName()} = new((ID3D12Device*)_device, frameCount);");
                    break;
                case StructuredBufferResourceModel structuredBufferModel:
                    yield return LineNode($"{resourceModel.Id.ToFieldName()} = new((ID3D12Device*)_device, {structuredBufferModel.Count});");
                    break;
                case RWStructuredBufferResourceModel rwStructuredBufferModel:
                    yield return LineNode($"{resourceModel.Id.ToFieldName()} = new((ID3D12Device*)_device, {rwStructuredBufferModel.Count});");
                    break;
                case TextureResourceModel textureModel:
                    yield return BlockNode(string.Empty)
                        .AddLines(BuildPipelineTextureCreationLines(
                            context, textureModel,
                            textureModel.Width?.ToString(CultureInfo.InvariantCulture) ?? "frameSize.X",
                            textureModel.Height?.ToString(CultureInfo.InvariantCulture) ?? "frameSize.Y"));
                    break;
            }
        }
    }

    // 1.2 Initialize DescriptorHeapSet
    private static IEnumerable<IGenerationNode> InitializeDescriptorHeapStatements(PipelineEmitterContext context)
    {
        // Accumulated descriptor counts of all pass instances: CbvSrvUav, Sampler, Rtv, Dsv.
        yield return LineNode("Vector4D<uint> descriptorsCount = Vector4D<uint>.Zero;");

        foreach (var node in context.SortedNodes)
            yield return LineNode($"descriptorsCount += {context.Definitions[node.Id].Class.GetQualifiedTypeName()}.D3D12.DescriptorsCount;");

        yield return LineNode("_heapSet = new((ID3D12Device*)_device, " +
                              "cbvSrvUavCount: descriptorsCount.X, " +
                              "samplerCount: descriptorsCount.Y, " +
                              "rtvCount: frameCount + descriptorsCount.Z, " +
                              "dsvCount: descriptorsCount.W);");
    }

    // 2. void InitializeBarriers()
    private static BlockGenerationNode InitializeBarriersMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializeBarriers()", "private");

        method.AddLine("NativeMemory.Free(_passBarriers);");
        method.AddLine($"_passBarriers = (ResourceBarrier*)NativeMemory.Alloc((nuint)({context.BarrierCount} * sizeof(ResourceBarrier)));");

        int index = 0;
        foreach (var transition in context.BarrierPlans.SelectMany(plan => plan.Barriers).Concat(context.NextFrameBarriers))
            method.AddLine(BuildBarrierAssignment(index++, transition));

        return method;
    }

    // 3. override void UploadResources(ref readonly FrameContext frameContext)
    private static BlockGenerationNode UploadResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void UploadResources(ref readonly FrameContext frameContext)", "protected", "override");

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            if (resourceModel is ConstantBufferResourceModel)
                method.AddLine($"{resourceModel.Id.ToFieldName()}.Upload(frameContext.FrameIndex);");
            else if (resourceModel is StructuredBufferResourceModel)
                method.AddLine($"{resourceModel.Id.ToFieldName()}.Upload(_cmd, _stagingBufferPool);");
        }

        return method;
    }

    // 4. override void ResizeResources(uint width, uint height)
    private static BlockGenerationNode ResizeResourcesMethod(
        PipelineEmitterContext context, List<TextureResourceModel> resizableTextures)
    {
        var method = MethodNode("void ResizeResources(uint width, uint height)", "protected", "override");

        foreach (var textureModel in resizableTextures)
        {
            List<string> lines = [$"{textureModel.Id.ToFieldName()}.Dispose();"];
            lines.AddRange(BuildPipelineTextureCreationLines(
                context, textureModel,
                textureModel.Width?.ToString(CultureInfo.InvariantCulture) ?? "width",
                textureModel.Height?.ToString(CultureInfo.InvariantCulture) ?? "height"));

            method.AddNode(BlockNode(string.Empty).AddLines(lines));
        }

        return method;
    }

    // 5. override void DisposeResources()
    private static BlockGenerationNode DisposeResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void DisposeResources()", "protected", "override");

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            if (resourceModel is BackBufferResourceModel) continue;
            method.AddLine($"{resourceModel.Id.ToFieldName()}.Dispose();");
        }

        return method;
    }

    // 6. override void InitializePasses(D3D12GraphicsResourceFactory resourceFactory)
    private static BlockGenerationNode InitializePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializePasses(D3D12GraphicsResourceFactory resourceFactory)", "protected", "override");

        method.AddLine("var frameSize = _swapChain.GetFrameSize();");
        method.AddNode(EmptyLineNode());

        int passIndex = 0;
        foreach (var node in context.SortedNodes)
        {
            if (passIndex++ > 0)
                method.AddNode(EmptyLineNode());

            string fieldName = node.Id.ToFieldName();

            method.AddLines(BuildPassBindingLines(context, node));
            method.AddLine($"{fieldName}.InitializePass(_graphicsDevice, _heapSet, resourceFactory, {fieldName}ResourceUsages, {fieldName}ResourceInitialStates, frameSize);");
        }

        // Pass resources exist now, so the barrier targets can be resolved.
        if (context.BarrierCount > 0)
        {
            method.AddNode(EmptyLineNode());
            method.AddLine("InitializeBarriers();");
        }

        return method;
    }

    // 7. override void UpdatePasses(in GameUpdateTime gameUpdateTime)
    private static BlockGenerationNode UpdatePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void UpdatePasses(in GameUpdateTime gameUpdateTime)", "protected", "override");

        foreach (var node in context.UpdatableNodes)
        {
            method.AddLine(context.CanCallUpdateDirectly(node.Id)
                ? $"{node.Id.ToFieldName()}.Update(in gameUpdateTime);"
                : $"((IGameUpdate){node.Id.ToFieldName()}).Update(in gameUpdateTime);");
        }

        return method;
    }

    // 8. override void ExecutePasses(ref readonly FrameContext frameContext)
    private static BlockGenerationNode ExecutePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void ExecutePasses(ref readonly FrameContext frameContext)", "protected", "override");

        int barrierOffset = 0;
        for (int i = 0; i < context.SortedNodes.Length; i++)
        {
            var node = context.SortedNodes[i];

            // Barriers of a pass are contiguous, so each boundary issues one call.
            if (i < context.BarrierPlans.Length && context.BarrierPlans[i].Barriers.Length > 0)
            {
                int barrierCount = context.BarrierPlans[i].Barriers.Length;

                method.AddLine($"_cmd->ResourceBarrier({barrierCount}, _passBarriers + {barrierOffset});");
                barrierOffset += barrierCount;
            }

            string fieldName = node.Id.ToFieldName();
            var definition = context.Definitions[node.Id];
            var backBufferName = definition.Parameters.BackBuffer?.Name;
            var hasBackBufferTarget = backBufferName is not null &&
                definition.Targets.Items.Any(target => target.Resource == backBufferName);

            List<string> arguments = ["_cmd"];
            if (hasBackBufferTarget) arguments.Add("frameContext.BackBufferHandle");

            method.AddLine($"{fieldName}.ExecutePass({string.Join(", ", arguments)});");
        }

        if (context.NextFrameBarriers.Length > 0)
            method.AddLine($"_cmd->ResourceBarrier({context.NextFrameBarriers.Length}, _passBarriers + {barrierOffset});");

        return method;
    }

    // 9. override void ResizePasses(uint width, uint height)
    private static BlockGenerationNode ResizePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void ResizePasses(uint width, uint height)", "protected", "override");

        int passIndex = 0;
        foreach (var node in context.SortedNodes)
        {
            if (passIndex++ > 0)
                method.AddNode(EmptyLineNode());

            string fieldName = node.Id.ToFieldName();

            // Resources may be recreated by their owning pass, so downstream
            // bindings must be refreshed before the pass recreates its views.
            method.AddLines(BuildPassBindingLines(context, node));
            method.AddLine($"{fieldName}.ResizePass(_graphicsDevice, _heapSet, width, height);");
        }

        // Recreated resources have new addresses; refresh the barrier targets.
        if (context.BarrierCount > 0)
        {
            method.AddNode(EmptyLineNode());
            method.AddLine("InitializeBarriers();");
        }

        return method;
    }

    // 10. override void DisposePasses()
    private static BlockGenerationNode DisposePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void DisposePasses()", "protected", "override");

        if (context.BarrierCount > 0)
        {
            method.AddLine("NativeMemory.Free(_passBarriers);");
            method.AddLine("_passBarriers = null;");
            method.AddNode(EmptyLineNode());
        }

        foreach (var node in context.SortedNodes)
            method.AddLine($"{node.Id.ToFieldName()}.DisposePass();");

        return method;
    }

    private static IEnumerable<string> BuildPipelineTextureCreationLines(
        PipelineEmitterContext context,
        TextureResourceModel textureModel,
        string widthExpression,
        string heightExpression)
    {
        string arraySize = textureModel is Texture2DArrayResourceModel arrayTextureModel
            ? arrayTextureModel.ArraySize.ToString(CultureInfo.InvariantCulture)
            : "1";

        ResourceUsageFlags usage = context.PipelineResourceUsages.TryGetValue(textureModel.Id, out var resourceUsage)
            ? resourceUsage
            : ResourceUsageFlags.None;

        BarrierState initialState = context.PipelineResourceInitialStates.TryGetValue(textureModel.Id, out var state)
            ? state
            : BarrierState.Common;

        string clearValue = ResolveOptimizeClearValue(textureModel) is { } clearValueExpression
            ? $", clearValue: {clearValueExpression}"
            : string.Empty;

        return
        [
            $"D3D12GraphicsTextureDescription description = D3D12GraphicsTextureDescription.Create({GetD3D12TextureFormat(textureModel.Format)}, {FormatUsage(usage)});",
            $"{textureModel.Id.ToFieldName()} = D3D12GraphicsTexture2D.Tex2D((ID3D12Device*)_device, description.ResourceFormat, {widthExpression}, {heightExpression}, {FormatBarrierState(initialState)}, arraySize: {arraySize}, mipLevels: 1, flags: description.Flags{clearValue});"
        ];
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
}
