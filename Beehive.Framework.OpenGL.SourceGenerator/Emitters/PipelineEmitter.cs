using System.Collections.Immutable;
using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.OpenGL.SourceGenerator.Emitters;

/// <summary>
/// Emits the OpenGL partial of a render pipeline: pass instances, pipeline resources
/// (textures, constant buffers and structured buffers) and the pass bindings.
/// </summary>
public static class PipelineEmitter
{
    public static FileGenerationNode Emit(
        RenderPipelineModel model,
        ImmutableDictionary<string, RenderPassModel> definitions,
        GeneratorRunningContext runningContext)
    {
        PipelineEmitterContext emitterContext = new(model, definitions, runningContext);

        return emitterContext.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode(
                        "GL(IWindowSurface windowSurface, GLGraphicsDevice graphicsDevice, IServiceProvider serviceProvider)" +
                        " : GLRenderPipeline(windowSurface, graphicsDevice)",
                        keywords: ["public", "sealed"])
                        .AddNodes(Fields(emitterContext))
                        .AddSpanLine()
                        .AddNodes(Methods(emitterContext))
                )
                .AddSpanLine()
                .AddNode(ProviderClass(model))
            )
            .AddSpanLine()
            .AddNode(ExtensionsClass(model))
            .WithFileNamespace()
            .AddUsingLines(
                "System",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.Hosting",
                "Beehive.Framework.Windowing",
                "Beehive.Framework.OpenGL.Graphics",
                "Beehive.Framework.OpenGL.Rendering",
                "Beehive.Framework.OpenGL.Rendering.Buffers",
                "Beehive.Framework.Rendering",
                "Beehive.Framework.Runtime",
                "Microsoft.Extensions.DependencyInjection",
                "Microsoft.Extensions.DependencyInjection.Extensions",
                "Silk.NET.Maths"
            );
    }

    private static IEnumerable<IGenerationNode> Fields(PipelineEmitterContext context)
    {
        if (!context.ShouldGenerateMembers) yield break;

        foreach (var node in context.SortedNodes)
        {
            string fieldType = $"{context.Definitions[node.Id].Class.GetQualifiedTypeName()}.GL";

            yield return FieldExpressionNode(node.Id.ToFieldName(), fieldType,
                expression: $"ActivatorUtilities.CreateInstance<{fieldType}>(serviceProvider)",
                keywords: ["private", "readonly"]);
        }

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            // The back buffer is owned by the swap chain.
            if (resourceModel is BackBufferResourceModel) continue;

            string? fieldType = resourceModel switch
            {
                Texture2DResourceModel or Texture2DArrayResourceModel => "GLTexture2D",
                ConstantBufferResourceModel constantBufferModel => GetConstantBufferType(constantBufferModel),
                StructuredBufferResourceModel structuredBufferModel => GetStructuredBufferType(structuredBufferModel),
                RWStructuredBufferResourceModel rwStructuredBufferModel => GetRWStructuredBufferType(rwStructuredBufferModel),
                _ => null
            };

            if (fieldType is null) continue;

            yield return FieldExpressionNode(resourceModel.Id.ToFieldName(), fieldType,
                expression: "null!", keywords: "private");
        }

        yield return SpanLineNode();
    }

    private static IEnumerable<IGenerationNode> Methods(PipelineEmitterContext context)
    {
        if (!context.ShouldGenerateMembers) yield break;

        yield return InitializeResourcesMethod(context);
        yield return SpanLineNode();
        yield return UploadResourcesMethod(context);
        yield return SpanLineNode();

        if (context.ResizableTextures.Length > 0)
        {
            yield return ResizeResourcesMethod(context);
            yield return SpanLineNode();
        }

        yield return DisposeResourcesMethod(context);
        yield return SpanLineNode();
        yield return InitializePassesMethod(context);
        yield return SpanLineNode();
        yield return UpdatePassesMethod(context);
        yield return SpanLineNode();
        yield return ExecutePassesMethod(context);
        yield return SpanLineNode();
        yield return ResizePassesMethod(context);
        yield return SpanLineNode();
        yield return DisposePassesMethod(context);
    }

    private static BlockGenerationNode InitializeResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializeResources()", "protected", "override");

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            switch (resourceModel)
            {
                case TextureResourceModel textureModel:
                    method.AddLine($"{textureModel.Id.ToFieldName()} = new(_gl, " +
                                   $"{ResolveTextureDimension(textureModel.Width, "_frameSize.X")}, " +
                                   $"{ResolveTextureDimension(textureModel.Height, "_frameSize.Y")}, " +
                                   $"{GLTextureHelper.ResolveInternalFormat(textureModel.Format)}, " +
                                   $"{GLTextureHelper.ResolveArraySize(textureModel)}, " +
                                   $"isArray: {GLTextureHelper.ResolveIsArray(textureModel)});");
                    break;

                case ConstantBufferResourceModel:
                    method.AddLine($"{resourceModel.Id.ToFieldName()} = new(_gl);");
                    break;

                case StructuredBufferResourceModel structuredBufferModel:
                    method.AddLine($"{resourceModel.Id.ToFieldName()} = new(_gl, {structuredBufferModel.Count});");
                    break;

                case RWStructuredBufferResourceModel rwStructuredBufferModel:
                    method.AddLine($"{resourceModel.Id.ToFieldName()} = new(_gl, {rwStructuredBufferModel.Count});");
                    break;
            }
        }

        return method;
    }

    private static BlockGenerationNode ResizeResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void ResizeResources(uint width, uint height)", "protected", "override");

        foreach (var textureModel in context.ResizableTextures)
        {
            method.AddLine($"{textureModel.Id.ToFieldName()}.Dispose();");
            method.AddLine($"{textureModel.Id.ToFieldName()} = new(_gl, " +
                           $"{ResolveTextureDimension(textureModel.Width, "width")}, " +
                           $"{ResolveTextureDimension(textureModel.Height, "height")}, " +
                           $"{GLTextureHelper.ResolveInternalFormat(textureModel.Format)}, " +
                           $"{GLTextureHelper.ResolveArraySize(textureModel)}, " +
                           $"isArray: {GLTextureHelper.ResolveIsArray(textureModel)});");
        }

        return method;
    }

    private static BlockGenerationNode UploadResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void UploadResources()", "protected", "override");

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            switch (resourceModel)
            {
                case ConstantBufferResourceModel:
                case StructuredBufferResourceModel:
                    method.AddLine($"{resourceModel.Id.ToFieldName()}.Upload();");
                    break;
            }
        }

        return method;
    }

    private static BlockGenerationNode DisposeResourcesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void DisposeResources()", "protected", "override");

        foreach (var resourceModel in context.Model.Resources.Items)
        {
            switch (resourceModel)
            {
                case TextureResourceModel:
                case ConstantBufferResourceModel:
                case StructuredBufferResourceModel:
                case RWStructuredBufferResourceModel:
                    method.AddLine($"{resourceModel.Id.ToFieldName()}.Dispose();");
                    break;
            }
        }

        return method;
    }

    private static BlockGenerationNode InitializePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void InitializePasses(GLGraphicsResourceFactory resourceFactory)", "protected", "override");

        method.AddLine("var frameSize = windowSurface.FrameSize;");
        method.AddNode(EmptyLineNode());

        int passIndex = 0;
        foreach (var node in context.SortedNodes)
        {
            if (passIndex++ > 0)
                method.AddNode(EmptyLineNode());

            method.AddLines(BuildPassBindingLines(context, node));
            method.AddLine($"{node.Id.ToFieldName()}.InitializePass(_graphicsDevice, resourceFactory, frameSize);");
        }

        return method;
    }

    private static BlockGenerationNode UpdatePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void UpdatePasses(in GameUpdateTime gameUpdateTime)", "protected", "override");

        foreach (var node in context.UpdatableNodes)
        {
            method.AddLine(context.CanCallUpdateDirectly(node.Id)
                ? $"{node.Id.ToFieldName()}.Update(in gameUpdateTime);"
                : $"((IGameUpdate){node.Id.ToFieldName()}).Update(in gameUpdateTime);");
        }

        return method;
    }

    private static BlockGenerationNode ExecutePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void ExecutePasses()", "protected", "override");

        // Fixed-function state is global in OpenGL, so the emitted calls only move
        // the live state from the previous pass to the next pass's required state.
        GLGraphicsState state = GLGraphicsState.Default;

        int passIndex = 0;
        foreach (var node in context.SortedNodes)
        {
            if (passIndex++ > 0)
                method.AddNode(EmptyLineNode());

            RenderPassModel definition = context.Definitions[node.Id];

            if (definition.Type == RenderPassKindModel.Graphics)
            {
                GLGraphicsState nextState = GLGraphicsState.FromPass(definition);
                if (EmitStateTransitions(method, state, nextState))
                    method.AddNode(EmptyLineNode());

                state = nextState;
            }

            method.AddLine($"{node.Id.ToFieldName()}.ExecutePass();");
        }

        // The device restores this state at creation time, so every frame must start
        // from it as well.
        if (!IsDefaultState(state))
        {
            method.AddNode(EmptyLineNode());
            EmitStateTransitions(method, state, GLGraphicsState.Default);
        }

        return method;
    }

    private static bool EmitStateTransitions(
        BlockGenerationNode method,
        GLGraphicsState current,
        GLGraphicsState next)
    {
        bool emitted = false;

        if (next.DepthTest != current.DepthTest)
        {
            method.AddLine(next.DepthTest
                ? "_gl.Enable(Silk.NET.OpenGL.EnableCap.DepthTest);"
                : "_gl.Disable(Silk.NET.OpenGL.EnableCap.DepthTest);");
            emitted = true;
        }

        if (next.DepthWrite != current.DepthWrite)
        {
            method.AddLine($"_gl.DepthMask({(next.DepthWrite ? "true" : "false")});");
            emitted = true;
        }

        if (next.CullFace != current.CullFace)
        {
            method.AddLine(next.CullFace
                ? "_gl.Enable(Silk.NET.OpenGL.EnableCap.CullFace);"
                : "_gl.Disable(Silk.NET.OpenGL.EnableCap.CullFace);");
            emitted = true;
        }

        if (next.Blend != current.Blend)
        {
            method.AddLine(next.Blend
                ? "_gl.Enable(Silk.NET.OpenGL.EnableCap.Blend);"
                : "_gl.Disable(Silk.NET.OpenGL.EnableCap.Blend);");
            emitted = true;
        }

        return emitted;
    }

    private static bool IsDefaultState(GLGraphicsState state) =>
        state.DepthTest == GLGraphicsState.Default.DepthTest &&
        state.DepthWrite == GLGraphicsState.Default.DepthWrite &&
        state.CullFace == GLGraphicsState.Default.CullFace &&
        state.Blend == GLGraphicsState.Default.Blend;

    /// <summary>
    /// Fixed-function state tracked across passes. Values that cannot vary between
    /// passes yet always stay equal to <see cref="Default"/> and emit no calls.
    /// </summary>
    private readonly struct GLGraphicsState
    {
        public bool DepthTest { get; }

        public bool DepthWrite { get; }

        public bool CullFace { get; }

        public bool Blend { get; }

        public GLGraphicsState(bool depthTest, bool depthWrite, bool cullFace, bool blend)
        {
            DepthTest = depthTest;
            DepthWrite = depthWrite;
            CullFace = cullFace;
            Blend = blend;
        }

        public static GLGraphicsState Default { get; } = new(
            depthTest: false,
            depthWrite: true,
            cullFace: true,
            blend: false);

        public static GLGraphicsState FromPass(RenderPassModel pass) => new(
            depthTest: pass.Targets.DepthStencilTarget is not null,
            depthWrite: true,
            cullFace: true,
            blend: false);
    }

    private static BlockGenerationNode ResizePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void ResizePasses(uint width, uint height)", "protected", "override");

        int passIndex = 0;
        foreach (var node in context.SortedNodes)
        {
            if (passIndex++ > 0)
                method.AddNode(EmptyLineNode());

            // Resources may be recreated by their owning pass, so downstream
            // bindings must be refreshed before the pass uses them again.
            method.AddLines(BuildPassBindingLines(context, node));
            method.AddLine($"{node.Id.ToFieldName()}.ResizePass(width, height);");
        }

        return method;
    }

    private static BlockGenerationNode DisposePassesMethod(PipelineEmitterContext context)
    {
        var method = MethodNode("void DisposePasses()", "protected", "override");

        foreach (var node in context.SortedNodes)
            method.AddLine($"{node.Id.ToFieldName()}.DisposePass();");

        return method;
    }

    private static IEnumerable<string> BuildPassBindingLines(PipelineEmitterContext context, RenderPassNode node)
    {
        string fieldName = node.Id.ToFieldName();

        foreach (var bindingModel in node.Pass.Bindings.ResourceBindings)
        {
            if (bindingModel.Resource is not null)
            {
                if (!context.ResourcesById.TryGetValue(bindingModel.Resource, out var resourceModel)) continue;
                if (resourceModel is BackBufferResourceModel) continue;

                yield return $"{fieldName}.{bindingModel.Name} = {resourceModel.Id.ToFieldName()};";
                continue;
            }

            yield return $"{fieldName}.{bindingModel.Name} = {bindingModel.SourcePass!.ToFieldName()}.{bindingModel.Output};";
        }
    }

    private static string ResolveTextureDimension(int? value, string frameSizeExpression) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? frameSizeExpression;

    private static BlockGenerationNode ProviderClass(RenderPipelineModel model)
    {
        return ClassNode("GLProvider(IServiceProvider serviceProvider) : IRenderPipelineProvider", keywords: ["public", "sealed"])
            .AddNodes(
                PropertyExpressionNode("Backend", "GraphicsBackend",
                    expression: "GraphicsBackend.OpenGL",
                    keywords: "public"
                ),
                MethodExpressionNode("IRenderPipeline CreateRenderPipeline()",
                    expression: $"ActivatorUtilities.CreateInstance<{model.Class.GetQualifiedTypeName()}.GL>(serviceProvider)",
                    keywords: "public"
                )
            );
    }

    private static BlockGenerationNode ExtensionsClass(RenderPipelineModel model)
    {
        return ClassNode("GLExtensions", keywords: ["public", "static"])
            .AddNode(
                MethodNode("GameApplicationBuilder AddOpenGLGeneratedPipeline(this GameApplicationBuilder builder)",
                        keywords: ["public", "static"])
                    .AddLines(
                        $"builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IRenderPipelineProvider, {model.Class.GetQualifiedTypeName()}.GLProvider>());",
                        "return builder;"
                    )
            );
    }

    private sealed class PipelineEmitterContext
    {
        private readonly HashSet<string> _directUpdatePasses = new(StringComparer.Ordinal);

        public bool ShouldGenerateMembers { get; }

        public ImmutableArray<RenderPassNode> SortedNodes { get; } = [];

        public ImmutableArray<RenderPassNode> UpdatableNodes { get; } = [];

        public RenderPipelineModel Model { get; }

        public INamedTypeSymbol Class { get; }

        public ImmutableDictionary<string, RenderPassModel> Definitions { get; }

        public ImmutableDictionary<string, RenderResourceModel> ResourcesById { get; }

        public ImmutableArray<TextureResourceModel> ResizableTextures { get; }

        public bool CanCallUpdateDirectly(string passId) => _directUpdatePasses.Contains(passId);

        public PipelineEmitterContext(
            RenderPipelineModel model,
            ImmutableDictionary<string, RenderPassModel> definitions,
            GeneratorRunningContext runningContext)
        {
            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            Definitions = definitions;
            ResourcesById = model.Resources.Items
                .ToImmutableDictionary(resource => resource.Id, resource => resource, StringComparer.Ordinal);
            ResizableTextures =
            [
                .. model.Resources.Items
                    .OfType<TextureResourceModel>()
                    .Where(GLTextureHelper.ShouldResize)
            ];

            var graph = RenderPipelineGraphBuilder.Build(model, definitions);
            if (!graph.TryTopologicalSort(out var topologicalSort) || topologicalSort.IsEmpty) return;

            SortedNodes = topologicalSort;
            ShouldGenerateMembers = true;

            var updateInterface = runningContext.GetSymbol("Beehive.Framework.Runtime.IGameUpdate");
            UpdatableNodes = SortedNodes
                .Where(node =>
                {
                    var definition = Definitions[node.Id];
                    var definitionClass = runningContext.GetSymbol(definition.Class);
                    return definitionClass.IsInterfaceImplemented(updateInterface);
                })
                .ToImmutableArray();

            var updateMethod = updateInterface.GetMembers("Update").OfType<IMethodSymbol>().FirstOrDefault();
            foreach (var node in UpdatableNodes)
            {
                var definitionClass = runningContext.GetSymbol(Definitions[node.Id].Class);
                if (definitionClass.IsPublicImplicitImplementation(updateMethod))
                    _directUpdatePasses.Add(node.Id);
            }
        }
    }
}
