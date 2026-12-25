using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PipelineEmitter
{
    private static BlockGenerationNode ProviderClass(RenderPipelineModel model)
    {
        string owner = model.Class.GetQualifiedTypeName();
        return ClassNode("MetalProvider(IServiceProvider serviceProvider) : IRenderPipelineProvider", "public", "sealed")
            .AddNode(PropertyExpressionNode("Backend", "GraphicsBackend", "GraphicsBackend.Metal", "public"))
            .AddNode(MethodExpressionNode("IRenderPipeline CreateRenderPipeline(IWindowSurface windowSurface)",
                $"ActivatorUtilities.CreateInstance<{owner}.Metal>(serviceProvider, windowSurface)", "public"));
    }

    private static BlockGenerationNode ExtensionsClass(string className, RenderPipelineModel model)
    {
        string owner = model.Class.GetQualifiedTypeName();
        return ClassNode($"{className}MetalExtensions", "public", "static")
            .AddNode(MethodNode("GameApplicationBuilder<T> AddMetalGeneratedPipeline<T>(this GameApplicationBuilder<T> builder) where T : GameApplication", "public", "static")
                .AddLines(
                    $"builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IRenderPipelineProvider, {owner}.MetalProvider>());",
                    "return builder;"));
    }
}
