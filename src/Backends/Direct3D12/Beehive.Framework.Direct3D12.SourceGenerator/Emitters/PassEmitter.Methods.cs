using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PassEmitter
{
    private static IEnumerable<IGenerationNode> Methods(PassEmitterContext context)
    {
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return InitializeRootSignatureMethod(context);
            yield return EmptyLineNode();
            yield return InitializePipelineStateMethod(context);
            yield return EmptyLineNode();
        }

        yield return InitializeResourcesMethod(context);
        yield return EmptyLineNode();

        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return InitializeDescriptorsMethod(context);
            yield return EmptyLineNode();
        }

        yield return InitializePassMethod(context);
        yield return EmptyLineNode();

        yield return ExecutePassMethod(context);
        yield return EmptyLineNode();

        yield return ResizePassMethod(context);
        yield return EmptyLineNode();

        yield return DisposePassMethod(context);
    }

    // 3. void InitializeResources(ID3D12Device10* device, uint width, uint height)
    private static BlockGenerationNode InitializeResourcesMethod(PassEmitterContext context)
    {
        var method = MethodNode("void InitializeResources(ID3D12Device10* device, uint width, uint height)", "private");

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            if (resourceModel is not TextureResourceModel textureModel) continue;

            method.AddNode(BlockNode(string.Empty)
                .AddLines(BuildTextureCreationLines(textureModel)));
        }

        return method;
    }

    // 4. void InitializeDescriptors(ID3D12Device10* device, D3D12DescriptorHeapSet descriptorHeapSet)
    private static BlockGenerationNode InitializeDescriptorsMethod(PassEmitterContext context)
    {
        var method = MethodNode("void InitializeDescriptors(ID3D12Device10* device, D3D12DescriptorHeapSet descriptorHeapSet)", "private");

        List<ColorTargetModel> colorTargets = [.. context.Model.Targets.ColorTargets];

        if (colorTargets.Any(target => context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer))
            method.AddNodes(BuildRenderTargetViewStatements(context, colorTargets));

        if (context.DepthStencilTarget is { } depthStencilTarget)
            method.AddNodes(BuildDepthStencilViewStatements(context, colorTargets, depthStencilTarget));

        if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
            method.AddNodes(BuildDescriptorTableStatements(context));

        return method;
    }

    // 4.1 Render Target Views
    private static IEnumerable<IGenerationNode> BuildRenderTargetViewStatements(
        PassEmitterContext context, List<ColorTargetModel> colorTargets)
    {
        yield return LineNode("D3D12DescriptorHeap rtvHeap = descriptorHeapSet[DescriptorHeapType.Rtv];");

        for (int targetIndex = 0; targetIndex < colorTargets.Count; targetIndex++)
        {
            ResourceReference reference = context.Resolve(colorTargets[targetIndex].Resource);

            // The back-buffer RTV is created by the swap chain; its handle arrives in ExecutePass.
            if (reference.Kind == ResourceKind.BackBuffer)
                continue;

            List<string> lines = ["rtvHeap.Allocate(out var handle, out _);"];
            lines.AddRange(BuildRenderTargetViewLines(reference, "handle"));
            lines.Add($"_targetHandles[{targetIndex}] = handle;");

            yield return BlockNode(string.Empty).AddLines(lines);
        }

        yield return SpanLineNode();
    }

    // 4.2 Depth Stencil View
    private static IEnumerable<IGenerationNode> BuildDepthStencilViewStatements(
        PassEmitterContext context, List<ColorTargetModel> colorTargets, DepthStencilTargetModel depthStencilTarget)
    {
        ResourceReference reference = context.Resolve(depthStencilTarget.Resource);

        if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray))
            throw new InvalidOperationException(
                $"Depth-stencil target '{depthStencilTarget.Resource}' of pass '{context.Model.Class}' is not a texture.");

        yield return LineNode("D3D12DescriptorHeap dsvHeap = descriptorHeapSet[DescriptorHeapType.Dsv];");

        // The resource may be typeless when it is also read as a shader resource,
        // so the concrete depth format is resolved from the created texture.
        List<string> lines = ["dsvHeap.Allocate(out var handle, out _);"];
        lines.AddRange(BuildDepthStencilViewLines(reference, "handle"));
        lines.Add($"_targetHandles[{colorTargets.Count}] = handle;");

        yield return BlockNode(string.Empty).AddLines(lines);
    }

    // 4.3 Descriptor Table Entries (SRV/UAV)
    private static IEnumerable<IGenerationNode> BuildDescriptorTableStatements(PassEmitterContext context)
    {
        int descriptorCount = context.DescriptorLayout.TableParameter.TableRange.Sum(range => range.Count);

        yield return LineNode("D3D12DescriptorHeap cbvSrvUavHeap = descriptorHeapSet[DescriptorHeapType.CbvSrvUav];");
        yield return LineNode($"cbvSrvUavHeap.AllocateRange({descriptorCount}, out var cpuHandle, out var gpuHandle);");
        yield return LineNode("_descriptorTableHandle = gpuHandle!.Value;");
        yield return LineNode("_descriptorTableCpuHandle = cpuHandle;");
        yield return SpanLineNode();

        yield return BlockNode(string.Empty)
            .AddLines(BuildDescriptorTableLines(context, "cpuHandle"));

        yield return SpanLineNode();
    }

    // 5. void InitializePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, D3D12GraphicsResourceFactory resourceFactory, ...)
    private static BlockGenerationNode InitializePassMethod(PassEmitterContext context)
    {
        string[] parameters =
        [
            "D3D12GraphicsDevice graphicsDevice",
            "D3D12DescriptorHeapSet descriptorHeapSet",
            "D3D12GraphicsResourceFactory resourceFactory",
            "IReadOnlyDictionary<string, D3D12GraphicsResourceUsage> resourceUsages",
            "IReadOnlyDictionary<string, ResourceStates> resourceInitialStates",
            "Vector2D<uint> frameSize"
        ];

        var method = MethodNode($"void InitializePass({string.Join(", ", parameters)})", "public");

        method.AddLine("ID3D12Device10* device = graphicsDevice.GetDevice();");
        method.AddLine("Silk.NET.Direct3D12.D3D12 api = graphicsDevice.GetD3D12Api();");
        method.AddLine("_resourceUsages = resourceUsages;");
        method.AddLine("_resourceInitialStates = resourceInitialStates;");
        method.AddNode(EmptyLineNode());

        method.AddLine("this.InitializeResources(device, frameSize.X, frameSize.Y);");
        method.AddNode(EmptyLineNode());

        if (context.Model.Type != RenderPassKindModel.Common)
        {
            method.AddLine("this.InitializeRootSignature(device, api);");
            method.AddLine("this.InitializePipelineState(device, api);");
            method.AddLine("this.InitializeDescriptors(device, descriptorHeapSet);");
            method.AddNode(SpanLineNode());
        }

        method.AddLine("_initializationStarted = true;");
        method.AddLine("((IRenderPass)this).OnInitialized(resourceFactory);");

        return method;
    }

    // 6. void ExecutePass(ID3D12GraphicsCommandList5* cmd, ..)
    private static BlockGenerationNode ExecutePassMethod(PassEmitterContext context)
    {
        string parameters = context.BackBufferTarget is not null
            ? "ID3D12GraphicsCommandList5* cmd, CpuDescriptorHandle backBufferHandle"
            : "ID3D12GraphicsCommandList5* cmd";

        var method = MethodNode($"void ExecutePass({parameters})", "public");

        method.AddNodes(PrepareExecuteTargetsStatements(context));
        method.AddNodes(ClearExecuteTargetsStatements(context));

        if (context.Model.Type != RenderPassKindModel.Common)
            method.AddNodes(BindExecutePipelineStateStatements(context));

        method.AddLine(context.CanCallExecuteDirectly
            ? "this.Execute<D3D12CommandRecorder>(commandRecorder);"
            : "((IRenderPass)this).Execute<D3D12CommandRecorder>(commandRecorder);");

        return method;
    }

    // 6.1 Prepare Targets
    private static IEnumerable<IGenerationNode> PrepareExecuteTargetsStatements(PassEmitterContext context)
    {
        if (context.BackBufferTarget is not null)
        {
            yield return LineNode($"_targetHandles[Targets.{context.BackBufferTarget.Resource}] = backBufferHandle;");
            yield return SpanLineNode();
        }

        if (context.Model.Targets.Count > 0)
        {
            int possibleRtvHandleCount = context.Model.Targets.Count - 1;
            (int rtvHandleCount, string dsvHandlePtr) = (context.DepthStencilTarget is not null) switch
            {
                true => (possibleRtvHandleCount, possibleRtvHandleCount == 0 ? "handles" : $"handles + {possibleRtvHandleCount}"),
                _ => (context.Model.Targets.Count, "null")
            };

            yield return FixedBlockNode("CpuDescriptorHandle* handles = _targetHandles")
                .AddLine($"cmd->OMSetRenderTargets({rtvHandleCount}, {(rtvHandleCount == 0 ? "null" : "handles")}, false, {dsvHandlePtr});");
            yield return SpanLineNode();
        }
    }

    // 6.2 Clear Targets
    private static IEnumerable<IGenerationNode> ClearExecuteTargetsStatements(PassEmitterContext context)
    {
        string targets = context.Model.Targets.Count > 0 ? "_targetHandles" : "[]";
        yield return LineNode($"D3D12CommandRecorder commandRecorder = new(cmd, {targets});");

        bool hasClears = false;
        foreach (var targetModel in context.Model.Targets.Items)
        {
            switch (targetModel)
            {
                case ColorTargetModel { ClearColor: { Length: 4 } clearColor }:
                    yield return LineNode(
                        $"commandRecorder.ClearColorTarget(Targets.{targetModel.Resource}, " +
                        $"new Vector4D<float>({string.Join(", ", clearColor.Select(FormatFloat))}));");
                    hasClears = true;
                    break;

                case DepthStencilTargetModel depthStencilTarget:
                {
                    string slot = $"Targets.{depthStencilTarget.Resource}";

                    if (depthStencilTarget is { ClearDepth: { } clearDepth, ClearStencil: { } clearStencil })
                    {
                        yield return LineNode($"commandRecorder.ClearDepthStencilTarget({slot}, {FormatFloat(clearDepth)}, {clearStencil});");
                        hasClears = true;
                    }
                    else if (depthStencilTarget.ClearDepth is { } depth)
                    {
                        yield return LineNode($"commandRecorder.ClearDepthTarget({slot}, {FormatFloat(depth)});");
                        hasClears = true;
                    }
                    else if (depthStencilTarget.ClearStencil is { } stencil)
                    {
                        yield return LineNode($"commandRecorder.ClearStencilTarget({slot}, {stencil});");
                        hasClears = true;
                    }

                    break;
                }
            }
        }

        if (hasClears)
            yield return SpanLineNode();
    }

    // 6.3 Prepare PipelineState
    private static IEnumerable<IGenerationNode> BindExecutePipelineStateStatements(PassEmitterContext context)
    {
        string rootSignaturePrefix = context.Model.Type switch
        {
            RenderPassKindModel.Graphics => "Graphics",
            RenderPassKindModel.Compute => "Compute",
            _ => throw new ArgumentOutOfRangeException() // Never Reach
        };

        yield return LineNode("cmd->SetPipelineState(_pipelineState);");
        yield return LineNode($"cmd->Set{rootSignaturePrefix}RootSignature(_rootSignature);");
        yield return SpanLineNode();

        foreach (var parameter in context.DescriptorLayout.RootParameters)
        {
            string viewType = parameter.RootDescriptor!.Value.BindingType switch
            {
                ShaderBindingType.ConstantBuffer => "ConstantBuffer",
                ShaderBindingType.ShaderResource => "ShaderResource",
                _ => throw new ArgumentOutOfRangeException() // Never Reach
            };

            yield return LineNode($"cmd->Set{rootSignaturePrefix}Root{viewType}View({parameter.ParameterIndex}, {parameter.BaseResource}.GetGpuVirtualAddress());");
        }

        if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
            yield return LineNode($"cmd->Set{rootSignaturePrefix}RootDescriptorTable({context.DescriptorLayout.TableParameter.ParameterIndex}, _descriptorTableHandle);");

        yield return SpanLineNode();
    }

    // 7. void ResizePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, uint width, uint height)
    private static BlockGenerationNode ResizePassMethod(PassEmitterContext context)
    {
        var method = MethodNode("void ResizePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, uint width, uint height)", "public");

        List<TextureResourceModel> resizableTextures =
            [.. context.Model.Resources.Items.OfType<TextureResourceModel>().Where(ShouldResizeTexture)];

        List<ColorTargetModel> colorTargets = [.. context.Model.Targets.ColorTargets];
        bool recreateViews = context.Model.Type != RenderPassKindModel.Common &&
            (colorTargets.Any(target => context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer)
             || context.DepthStencilTarget is not null
             || context.DescriptorLayout.TableParameter.TableRange.Count > 0);

        if (resizableTextures.Count == 0 && !recreateViews)
        {
            method.AddLine("((IRenderPass)this).OnResized(width, height);");
            return method;
        }

        method.AddLine("ID3D12Device10* device = graphicsDevice.GetDevice();");
        method.AddNode(SpanLineNode());

        if (resizableTextures.Count > 0)
            method.AddNodes(ResizeTextureStatements(resizableTextures));

        if (recreateViews)
            method.AddNodes(RecreateViewStatements(context, colorTargets));

        method.AddLine("((IRenderPass)this).OnResized(width, height);");

        return method;
    }

    // 7.1 Resize textures that follow the frame size.
    private static IEnumerable<IGenerationNode> ResizeTextureStatements(List<TextureResourceModel> resizableTextures)
    {
        foreach (var textureModel in resizableTextures)
        {
            List<string> lines = [$"{textureModel.Id.ToFieldName()}.Dispose();"];
            lines.AddRange(BuildTextureCreationLines(textureModel));

            yield return BlockNode(string.Empty).AddLines(lines);
        }

        yield return SpanLineNode();
    }

    // 7.2 Recreate views, reusing the descriptor handles allocated during initialization.
    private static IEnumerable<IGenerationNode> RecreateViewStatements(
        PassEmitterContext context, List<ColorTargetModel> colorTargets)
    {
        for (int targetIndex = 0; targetIndex < colorTargets.Count; targetIndex++)
        {
            ResourceReference reference = context.Resolve(colorTargets[targetIndex].Resource);

            // The back-buffer RTV is recreated by the swap chain.
            if (reference.Kind == ResourceKind.BackBuffer)
                continue;

            yield return BlockNode(string.Empty)
                .AddLines(BuildRenderTargetViewLines(reference, $"_targetHandles[{targetIndex}]"));
        }

        if (context.DepthStencilTarget is { } depthStencilTarget)
        {
            ResourceReference reference = context.Resolve(depthStencilTarget.Resource);

            yield return BlockNode(string.Empty)
                .AddLines(BuildDepthStencilViewLines(reference, $"_targetHandles[{colorTargets.Count}]"));
        }

        if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
        {
            yield return LineNode("D3D12DescriptorHeap cbvSrvUavHeap = descriptorHeapSet[DescriptorHeapType.CbvSrvUav];");
            yield return BlockNode(string.Empty)
                .AddLines(BuildDescriptorTableLines(context, "_descriptorTableCpuHandle"));
        }

        yield return SpanLineNode();
    }

    // 8. void DisposePass()
    private static BlockGenerationNode DisposePassMethod(PassEmitterContext context)
    {
        var method = MethodNode("void DisposePass()", "public");

        if (context.Model.Type != RenderPassKindModel.Common)
        {
            method.AddLine("_pipelineState.Dispose();");
            method.AddLine("_pipelineState = default;");
            method.AddLine("_rootSignature.Dispose();");
            method.AddLine("_rootSignature = default;");
            method.AddNode(SpanLineNode());
        }

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            if (resourceModel is TextureResourceModel)
                method.AddLine($"{resourceModel.Id.ToFieldName()}?.Dispose();");
        }

        method.AddNode(SpanLineNode());
        method.AddLine("if (_initializationStarted) ((IRenderPass)this).OnDisposed();");

        return method;
    }

    private static string ResolveTargetFormat(PassEmitterContext context, string resource) => ResolveTargetFormat(context.Resolve(resource));

    private static string ResolveTargetFormat(ResourceReference reference)
    {
        if (reference.Kind == ResourceKind.BackBuffer)
            return "global::Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm";

        if (reference.IsParameter)
        {
            // Parameters carry no format by default; the pass declares it in the pass XML.
            TextureFormatModel? format =
                reference.As<Texture2DParameterModel>()?.Format
                ?? reference.As<Texture2DArrayParameterModel>()?.Format;

            if (format is null)
                throw new InvalidOperationException($"Parameter '{reference.Name}' is used as a render target but does not declare a texture Format.");

            return GetD3D12TextureFormat(format.Value);
        }

        if (reference.Resource is TextureResourceModel textureModel)
            return GetD3D12TextureFormat(textureModel.Format);

        throw new ArgumentOutOfRangeException(nameof(reference));
    }

    private static string ResolveRtvDimension(ResourceReference reference) =>
        reference.Kind == ResourceKind.Texture2DArray ? "RtvDimension.Texture2Darray" : "RtvDimension.Texture2D";

    private static string ResolveDsvDimension(ResourceReference reference) =>
        reference.Kind == ResourceKind.Texture2DArray ? "DsvDimension.Texture2Darray" : "DsvDimension.Texture2D";

    // The schema has no slice selector yet, so array targets expose the whole array as its first slice.
    private static IEnumerable<string> ResolveArraySliceLines(ResourceReference reference, string descriptor)
    {
        if (reference.Kind != ResourceKind.Texture2DArray) return [];

        return
        [
            $"{descriptor}.Anonymous.Texture2DArray.FirstArraySlice = 0;",
            $"{descriptor}.Anonymous.Texture2DArray.ArraySize = 1;"
        ];
    }

    private static IEnumerable<string> BuildTextureCreationLines(TextureResourceModel textureModel)
    {
        string arraySize = textureModel is Texture2DArrayResourceModel arrayTextureModel
            ? arrayTextureModel.ArraySize.ToString(CultureInfo.InvariantCulture)
            : "1";
        string textureWidth = textureModel.Width?.ToString(CultureInfo.InvariantCulture) ?? "width";
        string textureHeight = textureModel.Height?.ToString(CultureInfo.InvariantCulture) ?? "height";

        string clearValue = ResolveOptimizeClearValue(textureModel) is { } clearValueExpression
            ? $", clearValue: {clearValueExpression}"
            : string.Empty;

        return
        [
            $"D3D12GraphicsTextureDescription description = D3D12GraphicsTextureDescription.Create({GetD3D12TextureFormat(textureModel.Format)}, _resourceUsages[\"{textureModel.Id}\"]);",
            $"{textureModel.Id.ToFieldName()} = D3D12GraphicsTexture2D.Tex2D((ID3D12Device*)device, description.ResourceFormat, {textureWidth}, {textureHeight}, _resourceInitialStates[\"{textureModel.Id}\"], arraySize: {arraySize}, mipLevels: 1, flags: description.Flags{clearValue});"
        ];
    }

    private static IEnumerable<string> BuildRenderTargetViewLines(ResourceReference reference, string handleExpression)
    {
        yield return "RenderTargetViewDesc rtvDesc = new();";
        yield return $"rtvDesc.Format = {ResolveTargetFormat(reference)};";
        yield return $"rtvDesc.ViewDimension = {ResolveRtvDimension(reference)};";

        foreach (string line in ResolveArraySliceLines(reference, "rtvDesc"))
            yield return line;

        yield return $"device->CreateRenderTargetView({reference.GetIdentifier()}.GetResource(), ref rtvDesc, {handleExpression});";
    }

    private static IEnumerable<string> BuildDepthStencilViewLines(ResourceReference reference, string handleExpression)
    {
        // The resource may be typeless when it is also read as a shader resource,
        // so the concrete depth format is resolved from the created texture.
        yield return "DepthStencilViewDesc dsvDesc = new();";
        yield return $"dsvDesc.Format = {reference.GetIdentifier()}.ResourceDesc.Format.GetDepthStencilFormat();";
        yield return $"dsvDesc.ViewDimension = {ResolveDsvDimension(reference)};";

        foreach (string line in ResolveArraySliceLines(reference, "dsvDesc"))
            yield return line;

        yield return $"device->CreateDepthStencilView({reference.GetIdentifier()}.GetResource(), ref dsvDesc, {handleExpression});";
    }

    private static IEnumerable<string> BuildDescriptorTableLines(PassEmitterContext context, string cpuHandleStartExpression)
    {
        int descriptorIndex = 0;
        foreach (var range in context.DescriptorLayout.TableParameter.TableRange)
        {
            foreach (string resourceName in range.Resources)
            {
                ResourceReference reference = context.Resolve(resourceName);
                string descriptorHandle = $"cbvSrvUavHeap.GetCpuHandle({cpuHandleStartExpression}, {descriptorIndex++})";

                switch (reference.Kind)
                {
                    case ResourceKind.Texture2D:
                    case ResourceKind.Texture2DArray:
                    {
                        string method = range.BindingType == ShaderBindingType.UnorderedAccess
                            ? "CreateUnorderedAccessView"
                            : "CreateShaderResourceView";
                        yield return $"{reference.GetIdentifier()}.{method}((ID3D12Device*)device, {descriptorHandle});";
                        break;
                    }
                    case ResourceKind.StructuredBuffer when range.BindingType == ShaderBindingType.ShaderResource:
                        yield return $"{reference.GetIdentifier()}.CreateShaderResourceView((ID3D12Device*)device, {descriptorHandle});";
                        break;
                    case ResourceKind.RWStructuredBuffer when range.BindingType == ShaderBindingType.UnorderedAccess:
                        yield return $"{reference.GetIdentifier()}.CreateUnorderedAccessView((ID3D12Device*)device, {descriptorHandle});";
                        break;
                    default:
                        throw new InvalidOperationException(
                            $"Descriptor table entry '{resourceName}' of pass '{context.Model.Class}' is not supported.");
                }
            }
        }
    }
}
