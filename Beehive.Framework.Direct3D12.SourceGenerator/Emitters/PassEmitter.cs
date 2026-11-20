using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PassEmitter
{
    private class PassEmitterContext
    {
        public RenderPassModel Model { get; }
        
        public RenderPassModel.RenderTargetModel? BackBufferTarget { get; }
        
        public RenderPassModel.DepthStencilTargetModel? DepthStencilTarget { get; }
        
        public PassEmitterContext(RenderPassModel model)
        {
            Model = model;
            
            DepthStencilTarget = model.Targets.FirstOrDefault(target => target is RenderPassModel.DepthStencilTargetModel)
                as RenderPassModel.DepthStencilTargetModel;
            BackBufferTarget = model.Targets.FirstOrDefault(target =>
                model.Parameters.TryGetValue(target.Resource, out var parameter) // BackBuffer always appears only within Parameters.
                && parameter.ResourceType == RenderResourceType.BackBuffer);
        }
    }
    
    public static FileGenerationNode Emit(RenderPassModel model)
    {
        PassEmitterContext emitterContext = new(model);
        
        return model.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode(
                        model.Class.InstanceConstructors
                            .Single()
                            .BuildPrimaryConstructorForwarding("D3D12"),
                        keywords: ["public", "unsafe", "sealed", "partial"]
                    )
                    .AddNodes(Fields(model))
                    .AddSpanLine()
                    .AddNodes(Properties(model))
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

    private static IEnumerable<IGenerationNode> Fields(RenderPassModel model)
    {
        // 1. Compiled Shader Resource Constant
        foreach (var shaderModel in model.Shaders)
        {
            yield return FieldExpressionNode($"{shaderModel.Type}ShaderResourceName", "string",
                expression: $"\"{model.Class.ToDisplayString()}.{shaderModel.Type}.dxil\"",
                keywords: ["public", "constant"]);
        }
        yield return SpanLineNode();
        
        // 2. CpuDescriptorHandle[] _targetHandles for RenderTargets
        if (!model.Targets.IsEmpty)
        {
            yield return FieldExpressionNode("_targetHandles", "CpuDescriptorHandle[]",
                expression: $"new CpuDescriptorHandle[{model.Targets.Length}]",
                keywords: ["private", "readonly"]);
        }
        yield return SpanLineNode();
        
        // 3. ID3D12PipelineState & ID3D12RootSignature for SetPipelineState()
        if (model.Type != RenderPassType.Common)
        {
            yield return FieldExpressionNode("_pipelineState", "ComPtr<ID3D12PipelineState>",
                expression: "default", keywords: "private");
            yield return FieldExpressionNode("_rootSignature", "ComPtr<ID3D12RootSignature>",
                expression: "default", keywords: "private");
        }
    }

    private static IEnumerable<IGenerationNode> Properties(RenderPassModel model)
    {
        // 1. Parameters
        foreach (var parameterModel in model.Parameters.Values)
        {
            // Do not generate backend properties for BackBuffer
            if (parameterModel is RenderPassModel.BackBufferParameterModel) continue;
            
            string propertyType = parameterModel switch
            {
                RenderPassModel.ConstantBufferParameterModel constantBufferModel => "new " + GetConstantBufferType(constantBufferModel),
                RenderPassModel.StructuredBufferParameterModel structuredBufferModel => "new " + GetStructuredBufferType(structuredBufferModel),
                _ => "object"
            };

            string setter = parameterModel switch
            {
                RenderPassModel.ConstantBufferParameterModel or
                RenderPassModel.StructuredBufferParameterModel => $"set {{ field = value; base.{parameterModel.Name} = value; }}",
                _ => "set;"
            };

            yield return PropertyWithAccessorsNode(parameterModel.Name, propertyType,
                setter: setter, keywords: "public");
        }

        // 2. Resources
        // foreach (var resourceModel in model.Resources.Values)
        // {
        //     
        // }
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
                
                int possibleRtvHandleCount = context.Model.Targets.Length - 1;
                (int rtvHandleCount, string dsvHandlePtr) = (context.DepthStencilTarget is not null) switch
                {
                    true => (possibleRtvHandleCount, possibleRtvHandleCount == 0 ? "handles" : $"handles + {possibleRtvHandleCount}"),
                    _ => (context.Model.Targets.Length, "null")
                };

                yield return LineNode("context.SetTargets(_targetHandles);");
                yield return EmptyLineNode();
                yield return FixedBlockNode("CpuDescriptorHandle* handles = _targetHandles")
                    .AddNode(LineNode($"cmd->OMSetRenderTargets({rtvHandleCount}, handles, false, {dsvHandlePtr});"));

                // 2. Prepare PipelineState
                if (context.Model.Type != RenderPassType.Common)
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
                if (context.Model.Type != RenderPassType.Common)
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
        if (!context.Model.Shaders.IsEmpty)
        {
            yield return LineNode("var assembly = GetType().Assembly;");
            foreach (var shaderModel in context.Model.Shaders)
            {
                yield return LineNode(
                    $"byte[] {$"{shaderModel.Type}ShaderByte".ToVariableName()} = " +
                    $"ShaderResources.ReadFromAssembly(assembly, {shaderModel.Type}ShaderResourceName);"
                );
            }
            
            yield return SpanLineNode();
        }
        #endregion

        #region 2. Create GraphicsPipelineStateDesc
        {
            yield return LineNode("GraphicsPipelineStateDesc pipelineStateDesc = new()");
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
        if (context.Model.InputLayoutClass != null)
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
            foreach (var targetModel in context.Model.Targets)
            {
                string targetFormat = null;
                string fieldName = targetModel is RenderPassModel.ColorTargetModel
                    ? $"RTVFormats[{rtvIndex++}]"
                    : "DSVFormat";

                if (context.Model.Parameters.TryGetValue(targetModel.Resource, out var parameter))
                {
                    if (parameter is RenderPassModel.BackBufferParameterModel)
                        targetFormat = "global::Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm";
                    else if (parameter is RenderPassModel.Texture2DParameterModel texture2DParameterModel)
                        ; // targetFormat = texture2DParameterModel.TextureFormat; // TODO:
                    else
                        throw new InvalidOperationException(); // TODO: Report
                }
                else if (context.Model.Resources.TryGetValue(targetModel.Resource, out var resource))
                {
                    if (resource is Texture2DModel texture2DModel)
                        ; // targetFormat = texture2DModel.Format; // TODO:
                    else
                        throw new InvalidOperationException(); // TODO: Report
                }
                else
                    throw new InvalidOperationException();

                yield return LineNode($"pipelineStateDesc.{fieldName} = {targetFormat};");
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
            foreach (var shaderModel in context.Model.Shaders)
            {
                string prefix = shaderModel.Type switch
                {
                    RenderShaderType.Vertex  => "VS",
                    RenderShaderType.Pixel   => "PS",
                    RenderShaderType.Compute => "CS",
                    _ => throw new ArgumentOutOfRangeException() // Never Reach
                };

                string ptrVariableName = $"{prefix.ToLowerInvariant()}BytePtr";
                string variableName    = $"{shaderModel.Type}ShaderByte".ToVariableName();
                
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
}
