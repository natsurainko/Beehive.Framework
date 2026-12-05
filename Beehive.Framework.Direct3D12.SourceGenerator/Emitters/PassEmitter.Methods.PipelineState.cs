using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PassEmitter
{
    // 2. void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
    private static BlockGenerationNode InitializePipelineStateMethod(PassEmitterContext context)
    {
        var method = MethodNode("void InitializePipelineState(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "private");

        if (context.Model.Shaders.Items.Count > 0)
            method.AddNodes(LoadShaderBytecodeStatements(context));

        bool isCompute = context.Model.Type == RenderPassKindModel.Compute;

        int numElements = 0;
        string pInputElementDescs = "null";
        if (!isCompute && context.InputLayout is not null)
            method.AddNodes(BuildInputLayoutStatements(context, out numElements, out pInputElementDescs));

        method.AddNodes(BuildPipelineStateDescStatements(context, numElements, pInputElementDescs));

        if (!isCompute)
            method.AddNodes(SetPipelineStateTargetsStatements(context));

        method.AddNodes(CompilePipelineStateStatements(context));

        if (!isCompute && context.InputLayout is not null)
            method.AddNodes(CleanPipelineStateStatements(context));

        return method;
    }

    // 2.1 Load Shader Bytecode
    private static IEnumerable<IGenerationNode> LoadShaderBytecodeStatements(PassEmitterContext context)
    {
        yield return LineNode("var assembly = GetType().Assembly;");
        foreach (var shaderModel in context.Model.Shaders.Items)
        {
            yield return LineNode(
                $"byte[] {$"{shaderModel.Stage}ShaderByte".ToVariableName()} = " +
                $"ShaderResources.ReadFromAssembly(assembly, {shaderModel.Stage}ShaderResourceName);"
            );
        }

        yield return SpanLineNode();
    }

    // 2.2 Create InputLayout
    private static List<IGenerationNode> BuildInputLayoutStatements(
        PassEmitterContext context, out int numElements, out string pInputElementDescs)
    {
        List<IGenerationNode> statements = [];
        InputLayoutModel inputLayout = context.InputLayout!;

        numElements = inputLayout.Fields.Length;
        pInputElementDescs = "pInputElementDescs";

        statements.Add(LineNode($"byte** semanticNames = stackalloc byte*[{numElements}];"));
        for (var i = 0; i < inputLayout.Fields.Length; i++)
            statements.Add(LineNode($"semanticNames[{i}] = (byte*)Marshal.StringToHGlobalAnsi(\"{inputLayout.Fields[i].Semantic.ToUpperInvariant()}\");"));
        statements.Add(SpanLineNode());
        
        statements.Add(LineNode($"InputElementDesc* pInputElementDescs = stackalloc InputElementDesc[{numElements}];"));
        for (var i = 0; i < inputLayout.Fields.Length; i++)
        {
            var fieldModel = inputLayout.Fields[i];
            statements.Add(LineNode(
                $"pInputElementDescs[{i}] = new InputElementDesc(" +
                $"semanticNames[{i}], " +
                $"{fieldModel.SemanticIndex}, " +
                $"{GetD3D12InputElementFormat(fieldModel.Type)}, " +
                $"0, " +
                $"(uint)Marshal.OffsetOf<{context.Model.InputLayout!.Class}>(nameof({context.Model.InputLayout!.Class}.{fieldModel.Name})), " +
                $"InputClassification.PerVertexData, " +
                $"0);"
            ));
        }

        statements.Add(SpanLineNode());

        return statements;
    }

    // 2.3 Create Pipeline State Desc
    private static IEnumerable<IGenerationNode> BuildPipelineStateDescStatements(PassEmitterContext context, int numElements, string pInputElementDescs)
    {
        if (context.Model.Type == RenderPassKindModel.Compute)
        {
            yield return LineNode("ComputePipelineStateDesc pipelineStateDesc = new();");
            yield return LineNode("pipelineStateDesc.PRootSignature = _rootSignature;");
        }
        else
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
    }

    // 2.4 Set Targets Properties
    private static IEnumerable<IGenerationNode> SetPipelineStateTargetsStatements(PassEmitterContext context)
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

    // 2.5 Compile PipelineState
    private static IEnumerable<IGenerationNode> CompilePipelineStateStatements(PassEmitterContext context)
    {
        List<IGenerationNode> setFieldStatements = [];
        foreach (var shaderModel in context.Model.Shaders.Items)
        {
            string prefix = shaderModel.Stage switch
            {
                ShaderStage.Vertex => "VS",
                ShaderStage.Pixel => "PS",
                ShaderStage.Compute => "CS",
                _ => throw new ArgumentOutOfRangeException()
            };

            string ptrVariableName = $"{prefix.ToLowerInvariant()}BytePtr";
            string variableName = $"{shaderModel.Stage}ShaderByte".ToVariableName();

            yield return LineNode($"fixed (byte* {ptrVariableName} = {variableName})");

            setFieldStatements.Add(LineNode(
                $"pipelineStateDesc.{prefix} = new ShaderBytecode {{ PShaderBytecode = {ptrVariableName}, BytecodeLength = (nuint){variableName}.Length }};"
            ));
        }

        string createPipelineStateFunction = context.Model.Type == RenderPassKindModel.Compute
            ? "CreateComputePipelineState"
            : "CreateGraphicsPipelineState";

        yield return BlockNode(string.Empty)
            .AddNodes(setFieldStatements)
            .AddLine($"SilkMarshal.ThrowHResult(device->{createPipelineStateFunction}(ref pipelineStateDesc, out _pipelineState));");
        yield return SpanLineNode();
    }

    // 2.6 Clean
    private static IEnumerable<IGenerationNode> CleanPipelineStateStatements(PassEmitterContext context)
    {
        for (var i = 0; i < context.InputLayout!.Fields.Length; i++)
            yield return LineNode($"Marshal.FreeHGlobal((IntPtr)semanticNames[{i}]);");
    }
}
