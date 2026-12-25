using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PipelineEmitter
{
    private static IEnumerable<IGenerationNode> Methods(PipelineEmitterContext context)
    {
        yield return InitializeResources(context);
        yield return SpanLineNode();
        yield return InitializePasses(context);
        yield return SpanLineNode();
        yield return MethodNode("void UpdatePasses(in GameUpdateTime time)", "protected", "override")
            .AddLines(context.UpdatableNodes.Select(node => $"((IGameUpdate){PassField(node.Id)}).Update(in time);"));
        yield return SpanLineNode();
        yield return UploadResources(context);
        yield return SpanLineNode();
        yield return MethodNode("void ExecutePasses(MTLCommandBuffer commandBuffer)", "protected", "override")
            .AddLines(new[] { "_userPipeline.OnBeforeExecute();" }
                .Concat(context.SortedNodes.Select(node => $"{PassField(node.Id)}.ExecutePass(commandBuffer);")));
        yield return SpanLineNode();
        yield return MethodNode("void ResizeResources(uint width, uint height)", "protected", "override")
            .AddLines(ResourceEmitter.Resize(context.Model.Resources.Items));
        yield return SpanLineNode();
        // Resize storage in place so forwarded pass outputs remain bound to their owner.
        yield return MethodNode("void ResizePasses(uint width, uint height)", "protected", "override")
            .AddLines(context.SortedNodes.Select(node => $"{PassField(node.Id)}.ResizePass(width, height);"));
        yield return SpanLineNode();
        yield return MethodNode("void DisposePasses()", "protected", "override")
            .AddLines(context.SortedNodes.Reverse().Select(node => $"{PassField(node.Id)}.DisposePass();"));
        yield return SpanLineNode();
        yield return MethodNode("void DisposeResources()", "protected", "override")
            .AddLines(context.Model.Resources.Items.Select(resource => $"{resource.Id.ToFieldName()}?.Dispose();"));
    }

    private static BlockGenerationNode InitializeResources(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializeResources(Vector2D<uint> size)", "protected", "override");
        foreach (var resource in context.Model.Resources.Items)
        {
            context.Graph.PipelineResourceUsages.TryGetValue(resource.Id, out var usage);
            string value = resource switch
            {
                BackBufferResourceModel => "new MetalTexture(Surface)",
                TextureResourceModel texture => ResourceEmitter.Texture(texture, "GraphicsDevice.Device", ResourceEmitter.Usage(usage)),
                ConstantBufferResourceModel => "new(GraphicsDevice)",
                StructuredBufferResourceModel structured => $"new(GraphicsDevice, {structured.Count}u)",
                RWStructuredBufferResourceModel writable => $"new(GraphicsDevice, {writable.Count}u)",
                _ => throw new NotSupportedException(resource.Id)
            };
            method.AddLine($"{resource.Id.ToFieldName()} = {value};");
            if (resource is ConstantBufferResourceModel or StructuredBufferResourceModel)
                method.AddLine($"_userPipeline.{resource.Id} = {resource.Id.ToFieldName()};");
        }

        return method;
    }

    private static BlockGenerationNode InitializePasses(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializePasses(MetalGraphicsResourceFactory factory, Vector2D<uint> size)", "protected", "override");
        foreach (var node in context.SortedNodes)
        {
            string field = PassField(node.Id);
            foreach (var binding in node.Pass.Bindings.ResourceBindings)
            {
                string source = binding.Resource is { } resource ? resource.ToFieldName()
                    : $"{PassField(binding.SourcePass!)}.{binding.Output}";
                method.AddLine($"{field}.{binding.Name} = {source};");
            }

            method.AddLine($"{field}.InitializePass(GraphicsDevice.Device, factory, size, {PassTextureUsagesField(node.Id)});");
        }

        return method;
    }

    private static BlockGenerationNode UploadResources(PipelineEmitterContext context)
    {
        var method = MethodNode("void UploadResources()", "protected", "override");
        method.AddLine("_userPipeline.OnBeforeUpload();");
        foreach (var resource in context.Model.Resources.Items)
        {
            context.Graph.PipelineResourceUsages.TryGetValue(resource.Id, out var usage);
            // The graph's texture usage flags do not track constant-buffer updates.
            if (resource is ConstantBufferResourceModel || (resource is StructuredBufferResourceModel && usage != ResourceUsageFlags.None))
                method.AddLine($"{resource.Id.ToFieldName()}.Upload();");
        }

        return method;
    }
}
