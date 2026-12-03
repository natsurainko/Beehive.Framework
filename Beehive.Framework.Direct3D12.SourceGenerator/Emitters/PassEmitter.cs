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
        
        public ColorTargetModel? BackBufferTarget { get; }
        
        public DepthStencilTargetModel? DepthStencilTarget { get; }
        
        public InputLayoutModel? InputLayout { get; }
        
        public DescriptorLayout DescriptorLayout { get; }
        
        // Explicit interface implementations are not callable through the class,
        // so those passes must go through the IRenderPass interface instead.
        public bool CanCallExecuteDirectly { get; }

        public PassEmitterContext(RenderPassModel model, GeneratorRunningContext runningContext)
        {
            var renderPassInterface = runningContext.GetSymbol("Beehive.Framework.Rendering.IRenderPass");
            var executeMethod = renderPassInterface.GetMembers("Execute").OfType<IMethodSymbol>().FirstOrDefault();
            
            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            CanCallExecuteDirectly = Class.IsPublicImplicitImplementation(executeMethod);
            DepthStencilTarget = model.Targets.DepthStencilTarget;
            
            var backBufferName = model.Parameters.BackBuffer?.Name;
            BackBufferTarget = backBufferName is null
                ? null
                : model.Targets.ColorTargets.FirstOrDefault(target => target.Resource == backBufferName);

            InputLayout = model.InputLayout != null && !string.IsNullOrEmpty(model.InputLayout.Class)
                ? InputLayoutModel.Parse(
                    runningContext.GetSymbol(model.InputLayout.Class), 
                    runningContext.GetNumericsSymbols(), 
                    runningContext.CancellationToken
                )
                : null;

            DescriptorLayout = DescriptorLayout.Build(model);
        }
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
        var model = context.Model;

        // 1. Compiled Shader Resource Constant
        foreach (var shaderModel in model.Shaders.Items)
        {
            yield return FieldExpressionNode($"{shaderModel.Stage}ShaderResourceName", "string",
                expression: $"\"{context.Class.ToDisplayString()}.{shaderModel.Stage}.dxil\"",
                keywords: ["public", "constant"]);
            yield return SpanLineNode();
        }
        
        // 2. CpuDescriptorHandle[] _targetHandles for RenderTargets
        //    GpuDescriptorHandle for DescriptorTable
        {
            if (model.Targets.Count > 0)
            {
                yield return FieldExpressionNode("_targetHandles", "CpuDescriptorHandle[]",
                    expression: $"new CpuDescriptorHandle[{model.Targets.Count}]",
                    keywords: ["private", "readonly"]);
            }
            if (context.DescriptorLayout.TableParameter.TableRange.Count > 0)
                yield return FieldNode("_descriptorTableHandle", "GpuDescriptorHandle",
                    keywords: ["private", "readonly"]);

            yield return SpanLineNode();
        }
        
        // 3. ID3D12PipelineState & ID3D12RootSignature for SetPipelineState()
        if (model.Type != RenderPassKindModel.Common)
        {
            yield return FieldExpressionNode("_pipelineState", "ComPtr<ID3D12PipelineState>",
                expression: "default", keywords: "private");
            yield return FieldExpressionNode("_rootSignature", "ComPtr<ID3D12RootSignature>",
                expression: "default", keywords: "private");
            yield return SpanLineNode();
        }
        
        // 4. Semantic Name Native byte*[]
        if (context.InputLayout != null)
        {
            yield return FieldExpressionNode("_semanticNames", "byte*[]",
                expression: $"new byte*[{context.InputLayout.Fields.Length}]", keywords: "private");
            yield return SpanLineNode();
        }
    }

    private static IEnumerable<IGenerationNode> Properties(PassEmitterContext context)
    {
        var parameters = context.Model.Parameters;

        // BackBuffer is not exposed as a backend property.

        // 1. Texture2D parameters
        foreach (var parameterModel in parameters.Textures)
        {
            yield return PropertyWithAccessorsNode(parameterModel.Name, "object",
                setter: "set;", keywords: "public");
        }

        // 2. ConstantBuffer parameters
        foreach (var parameterModel in parameters.ConstantBuffers)
        {
            yield return PropertyWithAccessorsNode(parameterModel.Name, "new " + GetConstantBufferType(parameterModel),
                setter: $"set {{ field = value; base.{parameterModel.Name} = value; }}", keywords: "public");
        }

        // 3. StructuredBuffer parameters
        foreach (var parameterModel in parameters.StructuredBuffers)
        {
            yield return PropertyWithAccessorsNode(parameterModel.Name, "new " + GetStructuredBufferType(parameterModel),
                setter: $"set {{ field = value; base.{parameterModel.Name} = value; }}", keywords: "public");
        }

        // Resources are intentionally not emitted here yet.
    }

    private static IEnumerable<IGenerationNode> Methods(PassEmitterContext context)
    {
        #region void InitializeRootSignatureStatements(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return MethodNode( "void InitializeRootSignature(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "public")
                .AddNodes(InitializeRootSignatureStatements(context));
            yield return SpanLineNode();
        }
        #endregion
        
        #region void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
        if (context.Model.Type != RenderPassKindModel.Common)
        {
            yield return MethodNode( "void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "public")
                .AddNodes(InitializePipelineStateStatements(context));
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
                
                if (context.Model.Type != RenderPassKindModel.Common) {
                    yield return LineNode("this.InitializeRootSignature(device, api);");
                    yield return LineNode("this.InitializePipelineState(device, api);");
                    yield return SpanLineNode();
                }
                
                yield return LineNode("((IRenderPass)this).OnInitialized(resourceFactory);");
            }
            
            yield return MethodNode("void InitializePass(D3D12GraphicsDevice graphicsDevice, D3D12GraphicsResourceFactory resourceFactory)", "public")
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
                        .AddLine($"cmd->OMSetRenderTargets({rtvHandleCount}, handles, false, {dsvHandlePtr});");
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

                if (context.InputLayout != null)
                {
                    yield return BlockNode("foreach (byte* semanticNamePtr in _semanticNames)")
                        .AddLine("Marshal.FreeHGlobal((IntPtr)semanticNamePtr);");
                    yield return LineNode("Array.Clear(_semanticNames);");
                    yield return LineNode("_semanticNames = [];");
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
                    $"parameterType: {ResolveRootParameterType(rootDescriptor.BindingType)}, " +
                    $"shaderVisibility: {ResolveShaderVisibility(parameter.ShaderStages)}, " +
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
                        $"rangeType: {ResolveDescriptorRangeType(range.BindingType)}, " +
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
                    $"shaderVisibility: {ResolveShaderVisibility(tableParameter.ShaderStages)}, " +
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
        
        // 3. Serialize and Compile Root Signature
        yield return LineNode("ComPtr<ID3D10Blob> signature = default;");
        yield return LineNode("ComPtr<ID3D10Blob> error = default;");
        yield return EmptyLineNode();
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
                
                for (var i = 0; i < context.InputLayout.Fields.Length; i++)
                    yield return LineNode($"_semanticNames[{i}] = (byte*)Marshal.StringToHGlobalAnsi(\"{context.InputLayout.Fields[i].Semantic.ToUpperInvariant()}\");");
                yield return SpanLineNode();
                
                yield return LineNode($"InputElementDesc* pInputElementDescs = stackalloc InputElementDesc[{numElements}];");
                for (var i = 0; i < context.InputLayout.Fields.Length; i++)
                {
                    var fieldModel = context.InputLayout.Fields[i];
                    yield return LineNode(
                        $"pInputElementDescs[{i}] = new InputElementDesc(" +
                        $"_semanticNames[{i}], " +
                        $"{fieldModel.SemanticIndex}, " +
                        $"{ResolveInputElementFormat(fieldModel.Type)}, " +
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
            {
                string? targetFormat = ResolveTargetFormat(context.Model, targetModel.Resource);
                yield return LineNode($"pipelineStateDesc.RTVFormats[{rtvIndex++}] = {targetFormat};");
            }

            if (context.Model.Targets.DepthStencilTarget is { } depthStencilTarget)
            {
                string? targetFormat = ResolveTargetFormat(context.Model, depthStencilTarget.Resource);
                yield return LineNode($"pipelineStateDesc.DSVFormat = {targetFormat};");
            }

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
                    _ => throw new ArgumentOutOfRangeException() // Never Reach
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
        }
        #endregion
    }

    private static string? ResolveTargetFormat(RenderPassModel model, string resource)
    {
        if (model.Parameters.BackBuffer is { } backBuffer && backBuffer.Name == resource)
            return "global::Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm";

        if (model.Parameters.Textures.Any(texture => texture.Name == resource))
            return null; // TODO: Resolve texture format

        if (model.Resources.Textures.Any(texture => texture.Id == resource))
            return null; // TODO: Resolve texture format

        throw new InvalidOperationException($"Resource '{resource}' is not declared by the pass.");
    }

    private static string ResolveInputElementFormat(string type) => type switch
    {
        "float" => "global::Silk.NET.DXGI.Format.FormatR32Float",
        "float2" => "global::Silk.NET.DXGI.Format.FormatR32G32Float",
        "float3" => "global::Silk.NET.DXGI.Format.FormatR32G32B32Float",
        "float4" => "global::Silk.NET.DXGI.Format.FormatR32G32B32A32Float",
        _ => throw new InvalidOperationException()
    };

    private static string ResolveRootParameterType(ShaderBindingType bindingType) => bindingType switch
    {
        ShaderBindingType.ConstantBuffer  => "RootParameterType.TypeCbv",
        ShaderBindingType.ShaderResource  => "RootParameterType.TypeSrv",
        ShaderBindingType.UnorderedAccess => "RootParameterType.TypeUav",
        _ => throw new ArgumentOutOfRangeException()
    };

    private static string ResolveDescriptorRangeType(ShaderBindingType bindingType) => bindingType switch
    {
        ShaderBindingType.ConstantBuffer  => "DescriptorRangeType.Cbv",
        ShaderBindingType.ShaderResource  => "DescriptorRangeType.Srv",
        ShaderBindingType.UnorderedAccess => "DescriptorRangeType.Uav",
        _ => throw new ArgumentOutOfRangeException()
    };
    
    private static string ResolveShaderVisibility(ShaderStage[] shaderStages)
    {
        if (shaderStages.Length == 1)
        {
            return shaderStages[0] switch
            {
                ShaderStage.Vertex => "ShaderVisibility.Vertex",
                ShaderStage.Pixel => "ShaderVisibility.Pixel",
                ShaderStage.Compute => "ShaderVisibility.All", // D3D12_SHADER_VISIBILITY has no Compute value; compute pipelines always use All.
                _ => throw new ArgumentOutOfRangeException() // Never Reach
            };
        }
        
        return "ShaderVisibility.All";
    }
    
}
