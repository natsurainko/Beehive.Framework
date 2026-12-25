using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PassEmitter
{
    private static IEnumerable<IGenerationNode> Methods(PassEmitterContext context)
    {
        yield return InitializePass(context);
        yield return SpanLineNode();
        yield return MethodExpressionNode("void ExecutePass(MTLCommandBuffer commands)",
            "_metalPass!.Execute(commands, this)", "public");
        yield return SpanLineNode();
        yield return MethodNode("void ResizePass(uint width, uint height)", "public")
            .AddLines(ResourceEmitter.Resize(context.Model.Resources.Items))
            .AddLine("((IRenderPass)this).OnResized(width, height);");
        yield return SpanLineNode();
        yield return DisposePass(context);
    }

    private static BlockGenerationNode InitializePass(PassEmitterContext context)
    {
        var model = context.Model;
        var method = MethodNode(
            "void InitializePass(MTLDevice device, MetalGraphicsResourceFactory factory, Vector2D<uint> size, IReadOnlyDictionary<string, MTLTextureUsage> textureUsages)",
            "public");

        foreach (var resource in model.Resources.Items)
        {
            string value = resource switch
            {
                TextureResourceModel texture => ResourceEmitter.Texture(texture, "device", $"textureUsages[\"{texture.Id}\"]"),
                StaticSamplerResourceModel sampler => ResourceEmitter.Sampler(sampler),
                _ => throw new NotSupportedException(resource.Id)
            };
            method.AddLine($"this.{resource.Id.ToFieldName()} = {value};");
        }

        string shader = $"device, GetType().Assembly, \"{model.Class.TrimGlobalPrefix()}\"";
        string pipeline = model.Type switch
        {
            RenderPassKindModel.Graphics => $"MetalPass.Graphics({shader}, {Targets(context)}, " +
                $"{Bindings(context, model.Shaders.VertexShader)}, {Bindings(context, model.Shaders.PixelShader)}, {InputLayout(context)})",
            RenderPassKindModel.Compute => $"MetalPass.Compute({shader}, {Bindings(context, model.Shaders.ComputeShader)})",
            _ => $"MetalPass.Common({Targets(context)})"
        };

        return method.AddLines($"_metalPass = {pipeline};", "((IRenderPass)this).OnInitialized(factory);");
    }

    private static BlockGenerationNode DisposePass(PassEmitterContext context)
    {
        var cleanup = BlockNode("finally").AddLines("_metalPass?.Dispose();", "_metalPass = null;");
        foreach (var resource in context.Model.Resources.Items)
        {
            cleanup.AddLine($"this.{resource.Id.ToFieldName()}?.Dispose();");
        }

        return MethodNode("void DisposePass()", "public")
            .AddNode(BlockNode("try").AddLine("if (_metalPass is not null) ((IRenderPass)this).OnDisposed();"))
            .AddNode(cleanup);
    }
}
