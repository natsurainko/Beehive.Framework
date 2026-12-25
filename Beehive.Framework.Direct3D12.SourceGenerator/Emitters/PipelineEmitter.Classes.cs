using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PipelineEmitter
{
    private static BlockGenerationNode ProviderClass(RenderPipelineModel model)
    {
        return ClassNode("D3D12Provider(IServiceProvider serviceProvider) : IRenderPipelineProvider", keywords: ["public", "sealed"])
            .AddNodes(
                PropertyExpressionNode("Backend", "GraphicsBackend",
                    expression: "GraphicsBackend.Direct3D12",
                    keywords: "public"
                ),
                MethodExpressionNode("IRenderPipeline CreateRenderPipeline(IWindowSurface windowSurface)",
                    expression: $"ActivatorUtilities.CreateInstance<{model.Class.GetQualifiedTypeName()}.D3D12>(serviceProvider, windowSurface)",
                    keywords: "public"
                )
            );
    }

    private static BlockGenerationNode ExtensionsClass(RenderPipelineModel model)
    {
        return ClassNode("D3D12Extensions", keywords: ["public", "static"])
            .AddNode(
                MethodNode("GameApplicationBuilder<T> AddDirect3D12GeneratedPipeline<T>(this GameApplicationBuilder<T> builder) where T : GameApplication",
                        keywords: ["public", "static"])
                    .AddLines(
                        $"builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IRenderPipelineProvider, {GetPipelineProviderType(model)}>());",
                        "return builder;"
                    )
            );
    }
}
