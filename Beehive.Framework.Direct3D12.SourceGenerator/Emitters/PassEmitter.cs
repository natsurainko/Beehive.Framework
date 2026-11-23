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

        public PassEmitterContext(RenderPassModel model, INamedTypeSymbol classSymbol)
        {
            Model = model;
            Class = classSymbol;
            DepthStencilTarget = model.Targets.DepthStencilTarget;
            
            var backBufferName = model.Parameters.BackBuffer?.Name;
            BackBufferTarget = backBufferName is null
                ? null
                : model.Targets.ColorTargets.FirstOrDefault(target => target.Resource == backBufferName);
        }
    }
    
    public static FileGenerationNode Emit(RenderPassModel model, GeneratorRunningContext runningContext)
    {
        var classSymbol = runningContext.GetSymbol(model.Class);
        PassEmitterContext emitterContext = new(model, classSymbol);
        
        return classSymbol.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode(
                        classSymbol.InstanceConstructors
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
                "Beehive.Framework.Content",
                "Beehive.Framework.Direct3D12.Graphics",
                "Beehive.Framework.Direct3D12.Helpers",
                "Beehive.Framework.Direct3D12.Rendering",
                "Beehive.Framework.Direct3D12.Rendering.Buffers",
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
        }
        yield return SpanLineNode();
        
        // 2. CpuDescriptorHandle[] _targetHandles for RenderTargets
        int targetCount = model.Targets.Count;
        if (targetCount > 0)
        {
            yield return FieldExpressionNode("_targetHandles", "CpuDescriptorHandle[]",
                expression: $"new CpuDescriptorHandle[{targetCount}]",
                keywords: ["private", "readonly"]);
        }
        yield return SpanLineNode();
        
        // 3. ID3D12PipelineState & ID3D12RootSignature for SetPipelineState()
        if (model.Type != RenderPassKindModel.Common)
        {
            yield return FieldExpressionNode("_pipelineState", "ComPtr<ID3D12PipelineState>",
                expression: "default", keywords: "private");
            yield return FieldExpressionNode("_rootSignature", "ComPtr<ID3D12RootSignature>",
                expression: "default", keywords: "private");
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
        {
            yield return MethodNode( "void InitializeRootSignature(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "public")
                .AddNodes(InitializeRootSignatureStatements(context));
            yield return SpanLineNode();
        }
        #endregion
        
        #region void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
        {
            yield return MethodNode( "void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "public")
                .AddNodes(InitializePipelineStateStatements(context));
            yield return SpanLineNode();
        }
        #endregion
        
        #region void InitializePass(D3D12GraphicsDevice graphicsDevice)
        {
            yield return MethodNode("void InitializePass(D3D12GraphicsDevice graphicsDevice)", "public")
                .AddLines(
                    "ID3D12Device10* device = graphicsDevice.GetDevice();",
                    "Silk.NET.Direct3D12.D3D12 api = graphicsDevice.GetD3D12Api();",
                    "",
                    "this.InitializeRootSignature(device, api);",
                    "this.InitializePipelineState(device, api);"
                );
            yield return SpanLineNode();
        }
        #endregion
        
        #region void PrepareBeforeExecute(ID3D12GraphicsCommandList5* cmd, D3D12RenderPassContext context, ..)
        {
            IEnumerable<string> Parameters()
            {
                yield return "ID3D12GraphicsCommandList5* cmd";
                yield return "D3D12RenderPassContext context";
                
                if (context.BackBufferTarget is not null)
                    yield return "CpuDescriptorHandle backBufferHandle";
            }
            
            IEnumerable<IGenerationNode> Statements()
            {
                // 1. Prepare Targets
                if (context.BackBufferTarget is not null)
                    yield return LineNode($"_targetHandles[Targets.{context.BackBufferTarget.Resource}] = backBufferHandle;");
                
                int targetCount = context.Model.Targets.Count;
                int possibleRtvHandleCount = targetCount - 1;
                (int rtvHandleCount, string dsvHandlePtr) = (context.DepthStencilTarget is not null) switch
                {
                    true => (possibleRtvHandleCount, possibleRtvHandleCount == 0 ? "handles" : $"handles + {possibleRtvHandleCount}"),
                    _ => (targetCount, "null")
                };

                yield return LineNode("context.SetTargets(_targetHandles);");
                yield return EmptyLineNode();
                yield return FixedBlockNode("CpuDescriptorHandle* handles = _targetHandles")
                    .AddNode(LineNode($"cmd->OMSetRenderTargets({rtvHandleCount}, handles, false, {dsvHandlePtr});"));

                // 2. Prepare PipelineState
                if (context.Model.Type != RenderPassKindModel.Common)
                {
                    yield return LineNode("cmd->SetPipelineState(_pipelineState);");
                    yield return LineNode("cmd->SetGraphicsRootSignature(_rootSignature);");
                }
            }
            
            yield return MethodNode($"void PrepareBeforeExecute({string.Join(", ", Parameters())})", "public")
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
            }
            
            yield return MethodNode("void DisposePass()", "public")
                .AddNodes(Statements());
        }
        #endregion
    }

    private static IEnumerable<IGenerationNode> InitializeRootSignatureStatements(PassEmitterContext context)
    {
        // 1. Create Variable and Set basic properties
        yield return LineNode("RootSignatureDesc rootSignatureDesc = new();");
        yield return LineNode("rootSignatureDesc.Flags = RootSignatureFlags.None;");

        // 2. Set Samples, TODO: Support Static Samples
        yield return LineNode("rootSignatureDesc.NumStaticSamplers = 0;");
        yield return LineNode("rootSignatureDesc.PStaticSamplers = null;");
        
        // 3. Create Parameters, TODO: 
        yield return LineNode("rootSignatureDesc.NumParameters = 0;");
        yield return LineNode("rootSignatureDesc.PParameters = null;");
        
        // 4. Serialize and Compile Root Signature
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

        #region 2. Create GraphicsPipelineStateDesc
        {
            yield return LineNode("GraphicsPipelineStateDesc pipelineStateDesc = new();");
            yield return LineNode("pipelineStateDesc.PRootSignature        = _rootSignature;");
            yield return LineNode("pipelineStateDesc.RasterizerState       = D3D12RasterizerDesc.Default();");
            yield return LineNode("pipelineStateDesc.BlendState            = D3D12BlendDesc.Default();");
            yield return LineNode("pipelineStateDesc.DepthStencilState     = D3D12DepthStencilDesc.Default();");
            yield return LineNode("pipelineStateDesc.PrimitiveTopologyType = PrimitiveTopologyType.Triangle;");
            yield return LineNode("pipelineStateDesc.SampleDesc.Count      = 1;");
            yield return LineNode("pipelineStateDesc.SampleMask            = 0xffffffff;");
            
            // TODO: 
        }
        #endregion

        #region 3. Create InputLayout
        if (context.Model.InputLayout is not null)
        {
            // TODO: Handle Input Layout Element
        }
        else
        {
            yield return LineNode("pipelineStateDesc.InputLayout = new InputLayoutDesc { NumElements = 0, PInputElementDescs = null };");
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
}
