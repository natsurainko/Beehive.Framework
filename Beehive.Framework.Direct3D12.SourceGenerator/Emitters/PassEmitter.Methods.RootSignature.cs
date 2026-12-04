using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PassEmitter
{
    // 1. void InitializeRootSignature(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)
    private static BlockGenerationNode InitializeRootSignatureMethod(PassEmitterContext context)
    {
        var method = MethodNode("void InitializeRootSignature(ID3D12Device10* device, global::Silk.NET.Direct3D12.D3D12 api)", "private");

        DescriptorParameter tableParameter = context.DescriptorLayout.TableParameter;
        if (tableParameter.TableRange.Count > 0)
            method.AddNodes(BuildDescriptorRangeStatements(tableParameter));

        int numParameters = context.DescriptorLayout.ParameterCount;
        string pParameters = "null";
        if (numParameters > 0)
            method.AddNodes(BuildRootParameterStatements(context, tableParameter, out pParameters));

        List<StaticSamplerResourceModel> staticSamplers = [.. context.Model.Resources.StaticSamplers];
        string pStaticSamplers = "null";
        if (staticSamplers.Count > 0)
            method.AddNodes(BuildStaticSamplerStatements(staticSamplers, out pStaticSamplers));

        method.AddNodes(BuildRootSignatureDescStatements(context, numParameters, pParameters, staticSamplers.Count, pStaticSamplers));
        method.AddNodes(SerializeRootSignatureStatements());

        return method;
    }

    // 1.1 Prepare Descriptor Ranges; declared before the root parameters so
    //     the pParameters[i] assignments stay contiguous.
    private static IEnumerable<IGenerationNode> BuildDescriptorRangeStatements(DescriptorParameter tableParameter)
    {
        yield return LineNode($"DescriptorRange* pDescriptorRanges = stackalloc DescriptorRange[{tableParameter.TableRange.Count}];");

        int descriptorOffset = 0;
        for (int i = 0; i < tableParameter.TableRange.Count; i++)
        {
            DescriptorTableRange range = tableParameter.TableRange[i];

            yield return LineNode(
                $"pDescriptorRanges[{i}] = new(" +
                $"rangeType: {GetD3D12DescriptorRangeType(range.BindingType)}, " +
                $"numDescriptors: {range.Count}, " +
                $"baseShaderRegister: {range.RangeBaseRegister}, " +
                $"registerSpace: 0, " +
                $"offsetInDescriptorsFromTableStart: {descriptorOffset});");

            descriptorOffset += range.Count;
        }

        yield return SpanLineNode();
    }

    // 1.2 Prepare RootSignature Parameters
    private static List<IGenerationNode> BuildRootParameterStatements(
        PassEmitterContext context, DescriptorParameter tableParameter, out string pParameters)
    {
        pParameters = "pParameters";
        
        List<IGenerationNode> statements =
        [
            LineNode($"RootParameter* pParameters = stackalloc RootParameter[{context.DescriptorLayout.ParameterCount}];")
        ];

        foreach (var parameter in context.DescriptorLayout.RootParameters)
        {
            var rootDescriptor = parameter.RootDescriptor!.Value;

            statements.Add(LineNode(
                $"pParameters[{parameter.ParameterIndex}] = new(" +
                $"parameterType: {GetD3D12RootParameterType(rootDescriptor.BindingType)}, " +
                $"shaderVisibility: ShaderVisibility.{ResolveShaderVisibility(parameter.ShaderStages)}, " +
                $"descriptor: new RootDescriptor(shaderRegister: {rootDescriptor.RootBaseRegister}, registerSpace: 0));"));
        }

        if (tableParameter.TableRange.Count > 0)
        {
            statements.Add(LineNode(
                $"pParameters[{tableParameter.ParameterIndex}] = new(" +
                $"parameterType: RootParameterType.TypeDescriptorTable, " +
                $"shaderVisibility: ShaderVisibility.{ResolveShaderVisibility(tableParameter.ShaderStages)}, " +
                $"descriptorTable: new RootDescriptorTable(" +
                $"numDescriptorRanges: {tableParameter.TableRange.Count}, " +
                $"pDescriptorRanges: pDescriptorRanges));"));
        }

        statements.Add(SpanLineNode());

        return statements;
    }

    // 1.3 Prepare Static Samplers
    private static List<IGenerationNode> BuildStaticSamplerStatements(
        List<StaticSamplerResourceModel> staticSamplers, out string pStaticSamplers)
    {
        pStaticSamplers = "pStaticSamplers";

        List<IGenerationNode> statements = 
        [
            LineNode($"StaticSamplerDesc* pStaticSamplers = stackalloc StaticSamplerDesc[{staticSamplers.Count}];")
        ];

        for (int i = 0; i < staticSamplers.Count; i++)
        {
            StaticSamplerResourceModel sampler = staticSamplers[i];

            statements.Add(LineNode(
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
                $"shaderVisibility: ShaderVisibility.All);"));
        }

        statements.Add(SpanLineNode());

        return statements;
    }

    // 1.4 Create RootSignature
    private static IEnumerable<IGenerationNode> BuildRootSignatureDescStatements(
        PassEmitterContext context, int numParameters, string pParameters, int staticSamplerCount, string pStaticSamplers)
    {
        List<string> rootSignatureDescFlags = ["RootSignatureFlags.None"];
        if (context.InputLayout != null)
            rootSignatureDescFlags.Add("RootSignatureFlags.AllowInputAssemblerInputLayout");

        yield return LineNode("RootSignatureDesc rootSignatureDesc = new();");
        yield return LineNode($"rootSignatureDesc.Flags = {(rootSignatureDescFlags.Count > 0 ? string.Join(" | ", rootSignatureDescFlags) : "RootSignatureFlags.None")};");
        yield return LineNode($"rootSignatureDesc.NumStaticSamplers = {staticSamplerCount};");
        yield return LineNode($"rootSignatureDesc.PStaticSamplers = {pStaticSamplers};");
        yield return LineNode($"rootSignatureDesc.NumParameters = {numParameters};");
        yield return LineNode($"rootSignatureDesc.PParameters = {pParameters};");
        yield return EmptyLineNode();
    }

    // 1.5 Serialize and Compile Root Signature
    private static IEnumerable<IGenerationNode> SerializeRootSignatureStatements()
    {
        yield return LineNode("ComPtr<ID3D10Blob> signature = default;");
        yield return LineNode("ComPtr<ID3D10Blob> error = default;");
        yield return LineNode("SilkMarshal.ThrowHResult(api.SerializeRootSignature(ref rootSignatureDesc, D3DRootSignatureVersion.Version1, ref signature, ref error));");
        yield return LineNode("SilkMarshal.ThrowHResult(device->CreateRootSignature(0, signature.GetBufferPointer(), signature.GetBufferSize(), out _rootSignature));");
    }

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
