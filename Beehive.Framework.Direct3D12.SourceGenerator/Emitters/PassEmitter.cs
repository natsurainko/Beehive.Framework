using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PassEmitter
{
    private class PassEmitterContext
    {
        public RenderPassModel Model { get; }
        
        public INamedTypeSymbol Class { get; }
        
        public bool CanCallExecuteDirectly { get; }
        
        public ColorTargetModel? BackBufferTarget { get; }
        
        public DepthStencilTargetModel? DepthStencilTarget { get; }
        
        public InputLayoutModel? InputLayout { get; }
        
        public DescriptorLayout DescriptorLayout { get; }

        public IReadOnlyDictionary<string, ResourceReference> References { get; }

        public PassEmitterContext(RenderPassModel model, GeneratorRunningContext runningContext)
        {
            var renderPassInterface = runningContext.GetSymbol("Beehive.Framework.Rendering.IRenderPass");
            var executeMethod = renderPassInterface.GetMembers("Execute").OfType<IMethodSymbol>().FirstOrDefault();

            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            CanCallExecuteDirectly = Class.IsPublicImplicitImplementation(executeMethod);
            DepthStencilTarget = model.Targets.DepthStencilTarget;
            References = ResourceReference.BuildLookup(model);

            var backBufferName = model.Parameters.BackBuffer?.Name;
            BackBufferTarget = backBufferName is not null
                ? model.Targets.ColorTargets.FirstOrDefault(target => target.Resource == backBufferName)
                : null;

            InputLayout = model.InputLayout is not null && !string.IsNullOrEmpty(model.InputLayout.Class)
                ? InputLayoutModel.Parse(runningContext.GetSymbol(model.InputLayout.Class), runningContext.GetNumericsSymbols(), runningContext.CancellationToken)
                : null;

            DescriptorLayout = DescriptorLayout.Build(model);
        }

        public ResourceReference Resolve(string reference) => References.TryGetValue(reference, out ResourceReference? resourceReference)
            ? resourceReference
            : throw new InvalidOperationException($"Resource '{reference}' is not declared by the pass '{Model.Class}'.");
    }
    
    public static FileGenerationNode Emit(RenderPassModel model, GeneratorRunningContext runningContext)
    {
        PassEmitterContext emitterContext = new(model, runningContext);
        
        return emitterContext.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode(
                        emitterContext.Class.InstanceConstructors
                            .Single()
                            .BuildPrimaryConstructorForwarding("D3D12"),
                        keywords: ["public", "unsafe", "sealed", "partial"]
                    )
                    .AddNodes(Fields(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Properties(emitterContext))
                    .AddSpanLine()
                    .AddNodes(Methods(emitterContext))
                )
            )
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "System.Collections.Generic",
                "System.Runtime.InteropServices",
                "Beehive.Framework.Content",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Direct3D12.Graphics",
                "Beehive.Framework.Direct3D12.Graphics.Command",
                "Beehive.Framework.Direct3D12.Graphics.Descriptor",
                "Beehive.Framework.Direct3D12.Helpers",
                "Beehive.Framework.Direct3D12.Rendering",
                "Beehive.Framework.Direct3D12.Rendering.Buffers",
                "Beehive.Framework.Rendering",
                "Silk.NET.Core.Native",
                "Silk.NET.Direct3D12",
                "Silk.NET.Maths"
            );
    }

    private static IEnumerable<IGenerationNode> Fields(PassEmitterContext context)
    {
        // 1. Compiled Shader Resource Constant
        foreach (var shaderModel in context.Model.Shaders.Items)
        {
            yield return FieldExpressionNode($"{shaderModel.Stage}ShaderResourceName", "string",
                expression: $"\"{context.Class.ToDisplayString()}.{shaderModel.Stage}.dxil\"",
                keywords: ["public", "const"]);
        }
        yield return SpanLineNode();
        
        // 2. CpuDescriptorHandle[] _targetHandles for RenderTargets
        //    GpuDescriptorHandle for DescriptorTable
        {
            if (context.Model.Targets.Count > 0)
            {
                yield return FieldExpressionNode("_targetHandles", "CpuDescriptorHandle[]",
                    expression: $"new CpuDescriptorHandle[{context.Model.Targets.Count}]",
                    keywords: ["private", "readonly"]);
            }
            if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
            {
                yield return FieldNode("_descriptorTableHandle", "GpuDescriptorHandle", keywords: "private");
                yield return FieldNode("_descriptorTableCpuHandle", "CpuDescriptorHandle", keywords: "private");
            }

            yield return SpanLineNode();
        }
        
        // 3. ID3D12PipelineState & ID3D12RootSignature for SetPipelineState()
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return FieldExpressionNode("_pipelineState", "ComPtr<ID3D12PipelineState>",
                expression: "default", keywords: "private");
            yield return FieldExpressionNode("_rootSignature", "ComPtr<ID3D12RootSignature>",
                expression: "default", keywords: "private");
        }

        yield return FieldExpressionNode("_resourceUsages", "IReadOnlyDictionary<string, D3D12GraphicsResourceUsage>",
            expression: "null!", keywords: "private");
        yield return FieldExpressionNode("_resourceInitialStates", "IReadOnlyDictionary<string, ResourceStates>",
            expression: "null!", keywords: "private");
        yield return SpanLineNode();
        
        // 4. Resources
        foreach (var reference in context.References.Values)
        {
            if (!reference.IsResource) continue;
            if (reference.Kind is ResourceKind.Texture2D or ResourceKind.Texture2DArray)
                yield return FieldNode(reference.GetIdentifier(), "D3D12GraphicsTexture2D", keywords: "private");
        }
        yield return SpanLineNode();
        
        // 5. Descriptor heap counts: CbvSrvUav, Sampler, Rtv, Dsv
        {
            (uint cbvSrvUavCount, uint samplerCount, uint rtvCount, uint dsvCount) = ResolveDescriptorsCount(context);

            yield return FieldExpressionNode("DescriptorsCount", "Vector4D<uint>",
                expression: $"new({cbvSrvUavCount}, {samplerCount}, {rtvCount}, {dsvCount})",
                keywords: ["public", "static", "readonly"]);
        }
    }

    private static (uint CbvSrvUav, uint Sampler, uint Rtv, uint Dsv) ResolveDescriptorsCount(PassEmitterContext context)
    {
        if (context.Model.Type == RenderPassKindModel.Common)
            return (0, 0, 0, 0);

        uint cbvSrvUavCount = (uint)context.DescriptorLayout.TableParameter.TableRange.Sum(range => range.Count);
        uint samplerCount = (uint)context.Model.Resources.Items.Count(resource => resource is StaticSamplerResourceModel);
        uint rtvCount = (uint)context.Model.Targets.ColorTargets.Count(target =>
            context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer);
        uint dsvCount = context.DepthStencilTarget is null ? 0u : 1u;

        return (cbvSrvUavCount, samplerCount, rtvCount, dsvCount);
    }

    private static IEnumerable<IGenerationNode> Properties(PassEmitterContext context)
    {
        // 1. Parameters
        foreach (var reference in context.References.Values)
        {
            if (!reference.IsParameter) continue;
            if (reference.GetD3D12Type() is not { } type) continue;

            string identifier = reference.GetIdentifier();

            // ConstantBuffer and StructuredBuffer hide the properties generated by the common pass emitter.
            bool hidesBaseProperty = reference.Kind is ResourceKind.ConstantBuffer or ResourceKind.StructuredBuffer;

            yield return PropertyWithAccessorsNode(identifier, type,
                setter: hidesBaseProperty
                    ? $"set {{ field = value; base.{identifier} = value; }}"
                    : "set;",
                keywords: hidesBaseProperty ? ["public", "new"] : ["public"]);
        }

        // 2. Outputs
        foreach (var outputModel in context.Model.Outputs.Items)
        {
            ResourceReference reference = context.Resolve(outputModel.Resource);

            if (reference.GetD3D12Type() is not { } type)
                throw new InvalidOperationException($"Output '{outputModel.Name}' of pass '{context.Model.Class}' references '{outputModel.Resource}', which has no generated member.");

            string identifier = reference.GetIdentifier();

            // A parameter's output name may equal its generated property; it is already exposed.
            if (reference.IsParameter && outputModel.Name == identifier)
                continue;

            yield return PropertyExpressionNode(outputModel.Name, type, identifier, keywords: "public");
        }
    }

    private static IEnumerable<IGenerationNode> Methods(PassEmitterContext context)
    {
        #region void InitializeRootSignatureStatements(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return MethodNode( "void InitializeRootSignature(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "private")
                .AddNodes(InitializeRootSignatureStatements(context));
            yield return SpanLineNode();
        }
        #endregion
        
        #region void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return MethodNode( "void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "private")
                .AddNodes(InitializePipelineStateStatements(context));
            yield return SpanLineNode();
        }
        #endregion

        #region void InitializeResources(ID3D12Device10* device, uint width, uint height)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                foreach (var resourceModel in context.Model.Resources.Items)
                {
                    if (resourceModel is not TextureResourceModel textureModel) continue;

                    yield return BlockNode(string.Empty)
                        .AddLines(BuildTextureCreationLines(textureModel));
                }
            }

            yield return MethodNode("void InitializeResources(ID3D12Device10* device, uint width, uint height)", "private")
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region void InitializeDescriptors(ID3D12Device10* device, D3D12DescriptorHeapSet descriptorHeapSet)
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                List<ColorTargetModel> colorTargets = [.. context.Model.Targets.ColorTargets];
                bool hasRenderTargetViews = colorTargets.Any(target => context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer);

                // 1. RTV
                if (hasRenderTargetViews)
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

                // 2. DSV
                if (context.DepthStencilTarget is { } depthStencilTarget)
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

                // 3. Descriptor table entries (SRV/UAV)
                if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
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
            }

            yield return MethodNode("void InitializeDescriptors(ID3D12Device10* device, D3D12DescriptorHeapSet descriptorHeapSet)", "private")
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion
        
        #region void InitializePass(D3D12GraphicsDevice graphicsDevice, D3D12GraphicsResourceFactory resourceFactory)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                yield return LineNode("ID3D12Device10* device = graphicsDevice.GetDevice();");
                yield return LineNode("Silk.NET.Direct3D12.D3D12 api = graphicsDevice.GetD3D12Api();");
                yield return LineNode("_resourceUsages = resourceUsages;");
                yield return LineNode("_resourceInitialStates = resourceInitialStates;");
                yield return SpanLineNode();

                yield return LineNode("this.InitializeResources(device, frameSize.X, frameSize.Y);");
                yield return SpanLineNode();

                if (context.Model.Type != RenderPassKindModel.Common)
                {
                    yield return LineNode("this.InitializeRootSignature(device, api);");
                    yield return LineNode("this.InitializePipelineState(device, api);");
                    yield return LineNode("this.InitializeDescriptors(device, descriptorHeapSet);");
                    yield return SpanLineNode();
                }

                yield return LineNode("((IRenderPass)this).OnInitialized(resourceFactory);");
            }

            yield return MethodNode("void InitializePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, D3D12GraphicsResourceFactory resourceFactory, IReadOnlyDictionary<string, D3D12GraphicsResourceUsage> resourceUsages, IReadOnlyDictionary<string, ResourceStates> resourceInitialStates, Vector2D<uint> frameSize)", "public")
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion
        
        #region void ExecutePass(ID3D12GraphicsCommandList5* cmd, ..)
        {
            IEnumerable<string> Parameters()
            {
                yield return "ID3D12GraphicsCommandList5* cmd";
                
                if (context.BackBufferTarget is not null)
                    yield return "CpuDescriptorHandle backBufferHandle";
            }
            
            IEnumerable<IGenerationNode> Statements()
            {
                // 1. Prepare Targets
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
                        .AddLine($"cmd->OMSetRenderTargets({rtvHandleCount}, {( rtvHandleCount == 0 ? "null" : "handles")}, false, {dsvHandlePtr});");
                    yield return SpanLineNode();
                }

                // 2. Clear Targets
                {
                    string targets = context.Model.Targets.Count > 0 ? "_targetHandles" : "null";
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

                // 3. Prepare PipelineState
                if (context.Model.Type != RenderPassKindModel.Common)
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
                    {
                        yield return LineNode($"cmd->Set{rootSignaturePrefix}RootDescriptorTable({context.DescriptorLayout.TableParameter.ParameterIndex}, _descriptorTableHandle);");
                    }
                    
                    yield return SpanLineNode();
                }
                
                // 4. Call User Execute Method
                yield return LineNode(context.CanCallExecuteDirectly
                    ? "this.Execute<D3D12CommandRecorder>(commandRecorder);"
                    : "((IRenderPass)this).Execute<D3D12CommandRecorder>(commandRecorder);");
            }
            
            yield return MethodNode($"void ExecutePass({string.Join(", ", Parameters())})", "public")
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region void ResizePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, uint width, uint height)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                List<TextureResourceModel> resizableTextures =
                    [.. context.Model.Resources.Items.OfType<TextureResourceModel>().Where(ShouldResizeTexture)];

                List<ColorTargetModel> colorTargets = [.. context.Model.Targets.ColorTargets];
                bool recreateViews = context.Model.Type != RenderPassKindModel.Common &&
                    (colorTargets.Any(target => context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer)
                     || context.DepthStencilTarget is not null
                     || context.DescriptorLayout.TableParameter.TableRange.Count > 0);

                if (resizableTextures.Count == 0 && !recreateViews)
                {
                    yield return LineNode("((IRenderPass)this).OnResized(width, height);");
                    yield break;
                }

                yield return LineNode("ID3D12Device10* device = graphicsDevice.GetDevice();");
                yield return SpanLineNode();

                // 1. Resize textures that follow the frame size.
                foreach (var textureModel in resizableTextures)
                {
                    List<string> lines = [$"{textureModel.Id.ToFieldName()}.Dispose();"];
                    lines.AddRange(BuildTextureCreationLines(textureModel));

                    yield return BlockNode(string.Empty).AddLines(lines);
                }

                if (resizableTextures.Count > 0)
                    yield return SpanLineNode();

                // 2. Recreate views, reusing the descriptor handles allocated during initialization.
                if (recreateViews)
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

                yield return LineNode("((IRenderPass)this).OnResized(width, height);");
            }

            yield return MethodNode("void ResizePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, uint width, uint height)", "public")
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region void DisposePass()
        {
            IEnumerable<IGenerationNode> Statements()
            {
                if (context.Model.Type != RenderPassKindModel.Common)
                {
                    yield return LineNode("_pipelineState.Dispose();");
                    yield return LineNode("_pipelineState = default;");
                    yield return LineNode("_rootSignature.Dispose();");
                    yield return LineNode("_rootSignature = default;");
                    yield return SpanLineNode();
                }

                foreach (var resourceModel in context.Model.Resources.Items)
                {
                    if (resourceModel is TextureResourceModel)
                        yield return LineNode($"{resourceModel.Id.ToFieldName()}.Dispose();");
                }

                yield return SpanLineNode();

                yield return LineNode("((IRenderPass)this).OnDisposed();");
            }
            
            yield return MethodNode("void DisposePass()", "public")
                .AddNodes(Statements());
        }
        #endregion
    }

    private static IEnumerable<IGenerationNode> InitializeRootSignatureStatements(PassEmitterContext context)
    {
        DescriptorParameter tableParameter = context.DescriptorLayout.TableParameter;
        bool hasDescriptorTable = tableParameter.TableRange.Count > 0;

        // 1. Prepare Descriptor Ranges; declared before the root parameters so the
        //    pParameters[i] assignments stay contiguous.
        if (hasDescriptorTable)
        {
            int descriptorRangeCount = tableParameter.TableRange.Count;

            yield return LineNode($"DescriptorRange* pDescriptorRanges = stackalloc DescriptorRange[{descriptorRangeCount}];");

            int descriptorOffset = 0;
            for (int i = 0; i < descriptorRangeCount; i++)
            {
                DescriptorTableRange range = tableParameter.TableRange[i];

                yield return LineNode(
                    $"pDescriptorRanges[{i}] = new(" +
                    $"rangeType: DescriptorRangeType.{ResolveRootParameterBindingType(range.BindingType)}, " +
                    $"numDescriptors: {range.Count}, " +
                    $"baseShaderRegister: {range.RangeBaseRegister}, " +
                    $"registerSpace: 0, " +
                    $"offsetInDescriptorsFromTableStart: {descriptorOffset});");

                descriptorOffset += range.Count;
            }

            yield return SpanLineNode();
        }

        // 2. Prepare RootSignature Parameters
        int numParameters = context.DescriptorLayout.ParameterCount;
        string pParameters = "null";

        if (numParameters > 0)
        {
            pParameters = "pParameters";
            yield return LineNode($"RootParameter* pParameters = stackalloc RootParameter[{numParameters}];");

            foreach (var parameter in context.DescriptorLayout.RootParameters)
            {
                var rootDescriptor = parameter.RootDescriptor!.Value;

                yield return LineNode(
                    $"pParameters[{parameter.ParameterIndex}] = new(" +
                    $"parameterType: RootParameterType.Type{ResolveRootParameterBindingType(rootDescriptor.BindingType)}, " +
                    $"shaderVisibility: ShaderVisibility.{ResolveShaderVisibility(parameter.ShaderStages)}, " +
                    $"descriptor: new RootDescriptor(shaderRegister: {rootDescriptor.RootBaseRegister}, registerSpace: 0));");
            }

            if (hasDescriptorTable)
            {
                yield return LineNode(
                    $"pParameters[{tableParameter.ParameterIndex}] = new(" +
                    $"parameterType: RootParameterType.TypeDescriptorTable, " +
                    $"shaderVisibility: ShaderVisibility.{ResolveShaderVisibility(tableParameter.ShaderStages)}, " +
                    $"descriptorTable: new RootDescriptorTable(" +
                    $"numDescriptorRanges: {tableParameter.TableRange.Count}, " +
                    $"pDescriptorRanges: pDescriptorRanges));");
            }

            yield return SpanLineNode();
        }

        // 3. Prepare Static Samplers
        List<StaticSamplerResourceModel> staticSamplers = [.. context.Model.Resources.Items.OfType<StaticSamplerResourceModel>()];
        string pStaticSamplers = "null";

        if (staticSamplers.Count > 0)
        {
            pStaticSamplers = "pStaticSamplers";

            yield return LineNode($"StaticSamplerDesc* pStaticSamplers = stackalloc StaticSamplerDesc[{staticSamplers.Count}];");
            for (int i = 0; i < staticSamplers.Count; i++)
            {
                StaticSamplerResourceModel sampler = staticSamplers[i];

                yield return LineNode(
                    $"pStaticSamplers[{i}] = new(" +
                    $"filter: Filter.{sampler.Filter}, " +
                    $"addressU: TextureAddressMode.{sampler.AddressU}, " +
                    $"addressV: TextureAddressMode.{sampler.AddressV}, " +
                    $"addressW: TextureAddressMode.{sampler.AddressW}, " +
                    $"mipLODBias: {FormatFloat(sampler.MipLODBias)}, " +
                    $"maxAnisotropy: {sampler.MaxAnisotropy}, " +
                    $"comparisonFunc: ComparisonFunc.{sampler.ComparisonFunc}, " +
                    $"borderColor: StaticBorderColor.{sampler.BorderColor}, " +
                    $"minLOD: {FormatFloat(sampler.MinLOD)}, " +
                    $"maxLOD: {FormatFloat(sampler.MaxLOD)}, " +
                    $"shaderRegister: {i}, " +
                    $"registerSpace: 0, " +
                    $"shaderVisibility: ShaderVisibility.All);");
            }

            yield return SpanLineNode();
        }

        // 4. Create RootSignature
        List<string> rootSignatureDescFlags = [ "RootSignatureFlags.None" ];
        if ( context.InputLayout != null)
            rootSignatureDescFlags.Add("RootSignatureFlags.AllowInputAssemblerInputLayout");

        yield return LineNode("RootSignatureDesc rootSignatureDesc = new();");
        yield return LineNode($"rootSignatureDesc.Flags = {( rootSignatureDescFlags.Count > 0 ? string.Join(" | ", rootSignatureDescFlags) : "RootSignatureFlags.None")};");
        yield return LineNode($"rootSignatureDesc.NumStaticSamplers = {staticSamplers.Count};");
        yield return LineNode($"rootSignatureDesc.PStaticSamplers = {pStaticSamplers};");
        yield return LineNode($"rootSignatureDesc.NumParameters = {numParameters};");
        yield return LineNode($"rootSignatureDesc.PParameters = {pParameters};");
        yield return EmptyLineNode();

        // 5. Serialize and Compile Root Signature
        yield return LineNode("ComPtr<ID3D10Blob> signature = default;");
        yield return LineNode("ComPtr<ID3D10Blob> error = default;");
        yield return LineNode("SilkMarshal.ThrowHResult(api.SerializeRootSignature(ref rootSignatureDesc, D3DRootSignatureVersion.Version1, ref signature, ref error));");
        yield return LineNode("SilkMarshal.ThrowHResult(device->CreateRootSignature(0, signature.GetBufferPointer(), signature.GetBufferSize(), out _rootSignature));");
    }
    
    private static IEnumerable<IGenerationNode> InitializePipelineStateStatements(PassEmitterContext context)
    {
        #region 1. Load Shader Bytecode
        var shaders = context.Model.Shaders.Items;
        if (shaders.Count > 0)
        {
            yield return LineNode("var assembly = GetType().Assembly;");
            foreach (var shaderModel in shaders)
            {
                yield return LineNode(
                    $"byte[] {$"{shaderModel.Stage}ShaderByte".ToVariableName()} = " +
                    $"ShaderResources.ReadFromAssembly(assembly, {shaderModel.Stage}ShaderResourceName);"
                );
            }
            
            yield return SpanLineNode();
        }
        #endregion

        #region 2. Create InputLayout
        int numElements;
        string pInputElementDescs;
        {
            if (context.InputLayout != null)
            {
                numElements = context.InputLayout.Fields.Length;
                pInputElementDescs = "pInputElementDescs";
                
                yield return LineNode($"byte** semanticNames = stackalloc byte*[{context.InputLayout.Fields.Length}];");
                for (var i = 0; i < context.InputLayout.Fields.Length; i++)
                    yield return LineNode($"semanticNames[{i}] = (byte*)Marshal.StringToHGlobalAnsi(\"{context.InputLayout.Fields[i].Semantic.ToUpperInvariant()}\");");
                
                yield return SpanLineNode();
                
                yield return LineNode($"InputElementDesc* pInputElementDescs = stackalloc InputElementDesc[{numElements}];");
                for (var i = 0; i < context.InputLayout.Fields.Length; i++)
                {
                    var fieldModel = context.InputLayout.Fields[i];
                    yield return LineNode(
                        $"pInputElementDescs[{i}] = new InputElementDesc(" +
                        $"semanticNames[{i}], " +
                        $"{fieldModel.SemanticIndex}, " +
                        $"{GetD3D12InputElementFormat(fieldModel.Type)}, " +
                        $"0, " +
                        $"(uint)Marshal.OffsetOf<{context.Model.InputLayout!.Class}>(nameof({context.Model.InputLayout!.Class}.{fieldModel.Name})), " +
                        $"InputClassification.PerVertexData, " +
                        $"0);"
                    );
                }
                yield return SpanLineNode();
            }
            else
            {
                numElements = 0;
                pInputElementDescs = "null";
            }
        }
        #endregion
        
        #region 3. Create GraphicsPipelineStateDesc
        {
            yield return LineNode("GraphicsPipelineStateDesc pipelineStateDesc = new();");
            yield return LineNode("pipelineStateDesc.PRootSignature        = _rootSignature;");
            yield return LineNode("pipelineStateDesc.RasterizerState       = D3D12RasterizerDesc.Default();");
            yield return LineNode("pipelineStateDesc.BlendState            = D3D12BlendDesc.Default();");
            yield return LineNode("pipelineStateDesc.DepthStencilState     = D3D12DepthStencilDesc.Default();");
            yield return LineNode("pipelineStateDesc.PrimitiveTopologyType = PrimitiveTopologyType.Triangle;");
            yield return LineNode("pipelineStateDesc.SampleDesc.Count      = 1;");
            yield return LineNode("pipelineStateDesc.SampleMask            = 0xffffffff;");
            yield return LineNode($"pipelineStateDesc.InputLayout           = new InputLayoutDesc {{ NumElements = {numElements}, PInputElementDescs = {pInputElementDescs} }};");
            
            // TODO: 
        }
        #endregion

        #region 4. Set Targets Properties
        {
            int rtvIndex = 0;
            
            foreach (var targetModel in context.Model.Targets.ColorTargets)
                yield return LineNode($"pipelineStateDesc.RTVFormats[{rtvIndex++}] = {ResolveTargetFormat(context, targetModel.Resource)};");
            if (context.DepthStencilTarget is not null)
                yield return LineNode($"pipelineStateDesc.DSVFormat = {ResolveTargetFormat(context, context.DepthStencilTarget.Resource)};");
            yield return LineNode($"pipelineStateDesc.NumRenderTargets = {rtvIndex};");

            if (context.DepthStencilTarget is null)
            {
                yield return LineNode("pipelineStateDesc.DepthStencilState.DepthEnable = false;");
                yield return LineNode("pipelineStateDesc.DepthStencilState.StencilEnable = false;");
            }
            
            yield return SpanLineNode();
        }
        #endregion

        #region 5. Compile PipelineState
        {
            List<IGenerationNode> setFieldStatements = [];
            foreach (var shaderModel in shaders)
            {
                string prefix = shaderModel.Stage switch
                {
                    ShaderStage.Vertex  => "VS",
                    ShaderStage.Pixel   => "PS",
                    ShaderStage.Compute => "CS",
                    _ => throw new ArgumentOutOfRangeException()
                };

                string ptrVariableName = $"{prefix.ToLowerInvariant()}BytePtr";
                string variableName    = $"{shaderModel.Stage}ShaderByte".ToVariableName();
                
                yield return LineNode($"fixed (byte* {ptrVariableName} = {variableName})");
                
                setFieldStatements.Add(LineNode(
                    $"pipelineStateDesc.{prefix} = new ShaderBytecode {{ PShaderBytecode = {ptrVariableName}, BytecodeLength = (nuint){variableName}.Length }};"
                ));
            }

            yield return BlockNode(string.Empty)
                .AddNodes(setFieldStatements)
                .AddLine("SilkMarshal.ThrowHResult(device->CreateGraphicsPipelineState(ref pipelineStateDesc, out _pipelineState));");
            yield return SpanLineNode();
        }
        #endregion

        #region 6. Clean
        {
            for (var i = 0; i < (context.InputLayout?.Fields.Length ?? 0); i++)
                yield return LineNode($"Marshal.FreeHGlobal((IntPtr)semanticNames[{i}]);");
        }
        #endregion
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
        if (reference.Kind != ResourceKind.Texture2DArray)
            return [];

        return
        [
            $"{descriptor}.Anonymous.Texture2DArray.FirstArraySlice = 0;",
            $"{descriptor}.Anonymous.Texture2DArray.ArraySize = 1;"
        ];
    }

    private static string FormatFloat(float value) => value switch
    {
        float.MaxValue => "float.MaxValue",
        float.MinValue => "float.MinValue",
        _ => value.ToString("R", CultureInfo.InvariantCulture) + "F"
    };

    private static bool IsDepthFormat(TextureFormatModel format) =>
        format is TextureFormatModel.D32_Float or TextureFormatModel.D24_UNorm_S8_UInt;

    /// <summary>
    /// Builds the optimized clear value expression from the schema's OptimizeClear* hints,
    /// or <see langword="null"/> when no hint applies to the texture format.
    /// </summary>
    private static string? ResolveOptimizeClearValue(TextureResourceModel textureModel)
    {
        if (IsDepthFormat(textureModel.Format))
        {
            if (textureModel.OptimizeClearDepth is null && textureModel.OptimizeClearStencil is null)
                return null;

            string depth = FormatFloat(textureModel.OptimizeClearDepth ?? 1f);
            string stencil = (textureModel.OptimizeClearStencil ?? 0).ToString(CultureInfo.InvariantCulture);

            return $"D3D12ClearValue.DepthStencil(description.ClearFormat, depth: {depth}, stencil: {stencil})";
        }

        if (textureModel.OptimizeClearColor is { Length: 4 } color)
            return "D3D12ClearValue.Color(description.ClearFormat, " + string.Join(", ", color.Select(FormatFloat)) + ")";

        return null;
    }

    private static bool ShouldResizeTexture(TextureResourceModel textureModel)
    {
        if (textureModel.ResizeMode != ResizeModeModel.ResizeToFrame)
            return false;

        // Explicit dimensions do not follow the frame size.
        return textureModel.Width is null || textureModel.Height is null;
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
                    default:
                        throw new InvalidOperationException(
                            $"Descriptor table entry '{resourceName}' of pass '{context.Model.Class}' is not supported.");
                }
            }
        }
    }

    private static string ResolveRootParameterBindingType(ShaderBindingType bindingType) => bindingType switch
    {
        ShaderBindingType.ConstantBuffer  => "Cbv",
        ShaderBindingType.ShaderResource  => "Srv",
        ShaderBindingType.UnorderedAccess => "Uav",
        _ => throw new ArgumentOutOfRangeException()
    };
    
    private static string ResolveShaderVisibility(ShaderStage[] shaderStages)
    {
        if (shaderStages.Length == 1)
        {
            return shaderStages[0] switch
            {
                ShaderStage.Vertex => "Vertex",
                ShaderStage.Pixel => "Pixel",
                ShaderStage.Compute => "All", // D3D12_SHADER_VISIBILITY has no Compute value; compute pipelines always use All.
                _ => throw new ArgumentOutOfRangeException() // Never Reach
            };
        }
        
        return "All";
    }
}
