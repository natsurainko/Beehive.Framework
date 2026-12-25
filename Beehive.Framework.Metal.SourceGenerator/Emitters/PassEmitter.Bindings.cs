using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PassEmitter
{
    private static string Targets(PassEmitterContext context)
    {
        var targets = context.Model.Targets;
        var colors = targets.ColorTargets.Select(color =>
        {
            string clear = color.ClearColor is { } values
                ? $"new MTLClearColor({string.Join(", ", values.Select(ResourceEmitter.Float))})" : "null";
            return $"new MetalColorTarget({context.References[color.Resource].Identifier()}, {clear})";
        });

        string depth = "null";
        if (targets.DepthStencilTarget is { } target)
        {
            string clear = target.ClearDepth is { } value ? ResourceEmitter.Float(value) : "null";
            depth = $"new MetalDepthTarget({context.References[target.Resource].Identifier()}, {clear}, {target.ClearStencilValue ?? "null"})";
        }

        return $"[{string.Join(", ", colors)}], {depth}";
    }

    private static string Bindings(PassEmitterContext context, ShaderStageModel? shader)
    {
        if (shader is null) return "null";
        if (shader.Bindings is null) return "[]";

        List<string> items = [];
        HashSet<(ShaderBindingType, int)> seen = [];
        foreach (var binding in shader.Bindings.Items)
        {
            // Match the pass-wide registers assigned by HlslShaderBindingEmitter.
            int slot;
            if (binding.BindingType == ShaderBindingType.Sampler)
            {
                if (!context.SamplerSlots.TryGetValue(binding.Resource, out slot))
                    throw new InvalidOperationException($"Unknown sampler {context.Model.Class}.{binding.Resource}.");
            }
            else if (!context.DescriptorLayout.TryGetRegister(binding.BindingType, binding.Resource, out slot))
            {
                throw new InvalidOperationException($"No HLSL register for {context.Model.Class}.{binding.Resource}.");
            }

            if (!seen.Add((binding.BindingType, slot))) continue;

            string type = binding.BindingType switch
            {
                ShaderBindingType.ConstantBuffer => "CBV",
                ShaderBindingType.ShaderResource => "SRV",
                ShaderBindingType.UnorderedAccess => "UAV",
                ShaderBindingType.Sampler => "SMP",
                _ => throw new ArgumentOutOfRangeException(nameof(binding.BindingType))
            };
            items.Add($"new MetalBinding(MetalRegister.{type}, {slot}, {context.References[binding.Resource].Identifier()})");
        }

        return $"[{string.Join(", ", items)}]";
    }

    private static string InputLayout(PassEmitterContext context)
    {
        if (context.InputLayout is not { } input) return "[], 0";

        string type = context.Model.InputLayout!.Class.GetQualifiedTypeName();
        var fields = input.Fields.Select(field =>
        {
            string format = field.Type switch
            {
                "float" => "Float",
                "float2" => "Float2",
                "float3" => "Float3",
                "float4" => "Float4",
                _ => throw new NotSupportedException(field.Type)
            };
            return $"new MetalVertexAttribute(\"{field.Semantic}{field.SemanticIndex}\", MTLVertexFormat.{format}, " +
                   $"(nuint)Marshal.OffsetOf<{type}>(nameof({type}.{field.Name})))";
        });

        return $"[{string.Join(", ", fields)}], (nuint)Marshal.SizeOf<{type}>()";
    }
}
