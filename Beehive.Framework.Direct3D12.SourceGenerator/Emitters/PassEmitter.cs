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
                "Silk.NET.Direct3D12"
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
                yield return FieldNode("_descriptorTableHandle", "GpuDescriptorHandle",
                    keywords: ["private", "readonly"]);

            yield return SpanLineNode();
        }
        
        // 3. ID3D12PipelineState & ID3D12RootSignature for SetPipelineState()
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return FieldExpressionNode("_pipelineState", "ComPtr<ID3D12PipelineState>",
                expression: "default", keywords: "private");
            yield return FieldExpressionNode("_rootSignature", "ComPtr<ID3D12RootSignature>",
                expression: "default", keywords: "private");
            yield return SpanLineNode();
        }
        
        // 4. Resources
        foreach (var reference in context.References.Values)
        {
            if (!reference.IsResource) continue;
            if (reference.Kind is ResourceKind.Texture2D or ResourceKind.Texture2DArray)
                yield return FieldNode(reference.GetIdentifier(), "D3D12GraphicsTexture2D", keywords: "private");
        }
        yield return SpanLineNode();
        
        // 5. Views Constant
        {
            
        }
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

        #region void InitializeResources(ID3D12Device10* device)
        {
            
        }
        #endregion

        #region void InitializeDescriptors(ID3D12Device10* device, D3D12DescriptorHeapSet descriptorHeapSet)
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                List<ColorTargetModel> colorTargets = [.. context.Model.Targets.ColorTargets];
                bool hasRenderTargetViews = colorTargets.Any(target => context.Resolve(target.Resource).Kind != ResourceKind.BackBuffer);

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
                        if (ResolveTargetFormat(reference) is { } format)
                        {
                            lines.Add("RenderTargetViewDesc rtvDesc = new();");
                            lines.Add($"rtvDesc.Format = {format};");
                            lines.Add($"rtvDesc.ViewDimension = {ResolveRtvDimension(reference)};");
                            lines.AddRange(ResolveArraySliceLines(reference, "rtvDesc"));
                            lines.Add($"device->CreateRenderTargetView({reference.GetIdentifier()}.GetResource(), ref rtvDesc, handle);");
                        }
                        else
                        {
                            // Texture parameters have no declared format; the view keeps the resource format.
                            lines.Add($"device->CreateRenderTargetView({reference.GetIdentifier()}.GetResource(), null, handle);");
                        }
                        lines.Add($"_targetHandles[{targetIndex}] = handle;");

                        yield return BlockNode(string.Empty).AddLines(lines);
                    }

                    yield return SpanLineNode();
                }

                if (context.DepthStencilTarget is { } depthStencilTarget)
                {
                    ResourceReference reference = context.Resolve(depthStencilTarget.Resource);

                    yield return LineNode("D3D12DescriptorHeap dsvHeap = descriptorHeapSet[DescriptorHeapType.Dsv];");

                    List<string> lines = ["dsvHeap.Allocate(out var handle, out _);"];
                    if (ResolveTargetFormat(reference) is { } format)
                    {
                        lines.Add("DepthStencilViewDesc dsvDesc = new();");
                        lines.Add($"dsvDesc.Format = {format};");
                        lines.Add($"dsvDesc.ViewDimension = {ResolveDsvDimension(reference)};");
                        lines.AddRange(ResolveArraySliceLines(reference, "dsvDesc"));
                        lines.Add($"device->CreateDepthStencilView({reference.GetIdentifier()}.GetResource(), ref dsvDesc, handle);");
                    }
                    else
                    {
                        // Texture parameters have no declared format; the view keeps the resource format.
                        lines.Add($"device->CreateDepthStencilView({reference.GetIdentifier()}.GetResource(), null, handle);");
                    }
                    lines.Add($"_targetHandles[{colorTargets.Count}] = handle;");

                    yield return BlockNode(string.Empty).AddLines(lines);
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
                yield return SpanLineNode();
                
                // yield return LineNode("this.InitializeResources(device);");
                
                if (context.Model.Type != RenderPassKindModel.Common)
                {
                    yield return LineNode("this.InitializeRootSignature(device, api);");
                    yield return LineNode("this.InitializePipelineState(device, api);");
                    yield return LineNode("this.InitializeDescriptors(device, descriptorHeapSet);");
                    yield return SpanLineNode();
                }
                
                yield return LineNode("((IRenderPass)this).OnInitialized(resourceFactory);");
            }
            
            yield return MethodNode("void InitializePass(D3D12GraphicsDevice graphicsDevice, D3D12DescriptorHeapSet descriptorHeapSet, D3D12GraphicsResourceFactory resourceFactory)", "public")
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

                // 2. Prepare PipelineState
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
                
                // 3. Call User Execute Method
                string targets = context.Model.Targets.Count > 0 ? "_targetHandles" : "null";
                yield return LineNode($"D3D12CommandRecorder commandRecorder = new(cmd, {targets});");
                yield return LineNode(context.CanCallExecuteDirectly
                    ? "this.Execute<D3D12CommandRecorder>(commandRecorder);"
                    : "((IRenderPass)this).Execute<D3D12CommandRecorder>(commandRecorder);");
            }
            
            yield return MethodNode($"void ExecutePass({string.Join(", ", Parameters())})", "public")
                .AddNodes(Statements());
            yield return SpanLineNode();
        }
        #endregion

        #region void ResizePass(uint width, uint height)
        {
            IEnumerable<IGenerationNode> Statements()
            {
                yield return LineNode("((IRenderPass)this).OnResized(width, height);");
            }
            
            yield return MethodNode("void ResizePass(uint width, uint height)", "public")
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
                
                yield return LineNode("((IRenderPass)this).OnDisposed();");
            }
            
            yield return MethodNode("void DisposePass()", "public")
                .AddNodes(Statements());
        }
        #endregion
    }

    private static IEnumerable<IGenerationNode> InitializeRootSignatureStatements(PassEmitterContext context)
    {
        // 1. Prepare RootSignature Parameters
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

            if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
            {
                DescriptorParameter tableParameter = context.DescriptorLayout.TableParameter;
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
                yield return LineNode(
                    $"pParameters[{tableParameter.ParameterIndex}] = new(" +
                    $"parameterType: RootParameterType.TypeDescriptorTable, " +
                    $"shaderVisibility: ShaderVisibility.{ResolveShaderVisibility(tableParameter.ShaderStages)}, " +
                    $"descriptorTable: new RootDescriptorTable(" +
                    $"numDescriptorRanges: {descriptorRangeCount}, " +
                    $"pDescriptorRanges: pDescriptorRanges));");
            }
            
            yield return SpanLineNode();
        }
        
        // 2. Create RootSignature
        List<string> rootSignatureDescFlags = [ "RootSignatureFlags.None" ];
        if ( context.InputLayout != null)
            rootSignatureDescFlags.Add("RootSignatureFlags.AllowInputAssemblerInputLayout");
        
        yield return LineNode("RootSignatureDesc rootSignatureDesc = new();");
        yield return LineNode($"rootSignatureDesc.Flags = {( rootSignatureDescFlags.Count > 0 ? string.Join(" | ", rootSignatureDescFlags) : "RootSignatureFlags.None")};");
        yield return LineNode("rootSignatureDesc.NumStaticSamplers = 0;");
        yield return LineNode("rootSignatureDesc.PStaticSamplers = null;"); // TODO: Support Static Samples
        yield return LineNode($"rootSignatureDesc.NumParameters = {numParameters};");
        yield return LineNode($"rootSignatureDesc.PParameters = {pParameters};");
        yield return EmptyLineNode();
        
        // 3. Serialize and Compile Root Signature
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

    private static string? ResolveTargetFormat(PassEmitterContext context, string resource) => ResolveTargetFormat(context.Resolve(resource));
    
    private static string? ResolveTargetFormat(ResourceReference reference)
    {
        if (reference.Kind == ResourceKind.BackBuffer)
            return "global::Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm";

        if (reference is { IsParameter: true, Kind: ResourceKind.Texture2D or ResourceKind.Texture2DArray })
            return null; // TODO: Resolve texture format

        if (reference.Resource is TextureResourceModel textureModel)
            return GetD3D12TextureFormat(textureModel.Format);

        throw new ArgumentOutOfRangeException();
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
