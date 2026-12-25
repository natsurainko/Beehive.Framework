using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.OpenGL.SourceGenerator.Emitters;

/// <summary>
/// Emits the OpenGL partial of a render pass: textures and framebuffer attachments,
/// constant buffers, sampled textures, static samplers and graphics pipeline state.
/// </summary>
public static class PassEmitter
{
    public static FileGenerationNode Emit(
        RenderPassModel model,
        GeneratorRunningContext runningContext,
        GLBindingMap? bindingMap = null)
    {
        PassEmitterContext emitterContext = new(model, runningContext, bindingMap);

        return emitterContext.Class.GenPartialClassFile(b => b
                .AddNode(
                    ClassNode(
                        emitterContext.Class.InstanceConstructors
                            .Single()
                            .BuildPrimaryConstructorForwarding("GL"),
                        keywords: ["public", "sealed", "partial"]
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
                "System",
                "System.Numerics",
                "System.Runtime.InteropServices",
                "System.Text",
                "Beehive.Framework.Content",
                "Beehive.Framework.Graphics",
                "Beehive.Framework.OpenGL.Graphics",
                "Beehive.Framework.OpenGL.Windowing",
                "Beehive.Framework.OpenGL.Graphics.Command",
                "Beehive.Framework.OpenGL.Rendering.Buffers",
                "Beehive.Framework.Rendering",
                "Silk.NET.Maths"
            );
    }

    private static IEnumerable<IGenerationNode> Properties(PassEmitterContext context)
    {
        foreach (var node in ParameterProperties(context)) yield return node;
        foreach (var node in OutputProperties(context)) yield return node;
    }

    private static IEnumerable<IGenerationNode> ParameterProperties(PassEmitterContext context)
    {
        foreach (var reference in context.References.Values)
        {
            if (!reference.IsParameter) continue;
            if (reference.GetGLType() is not { } type) continue;

            string identifier = reference.GetIdentifier();

            // ConstantBuffer and StructuredBuffer hide the base property generated
            // by the common pass emitter.
            bool hidesBaseProperty = reference.Kind is
                ResourceKind.ConstantBuffer or
                ResourceKind.StructuredBuffer;

            yield return PropertyWithAccessorsExpressionNode(identifier, type,
                expression: "null!",
                setter: hidesBaseProperty
                    ? $"set {{ field = value; base.{identifier} = value; }}"
                    : "set;",
                keywords: hidesBaseProperty ? ["public", "new"] : ["public"]);
        }
    }

    private static IEnumerable<IGenerationNode> OutputProperties(PassEmitterContext context)
    {
        foreach (var outputModel in context.Model.Outputs.Items)
        {
            ResourceReference reference = context.Resolve(outputModel.Resource);
            if (reference.GetGLType() is not { } type) continue;

            string identifier = reference.GetIdentifier();

            // A parameter's output name may equal its generated property; it is already exposed.
            if (reference.IsParameter && outputModel.Name == identifier)
                continue;

            yield return PropertyExpressionNode(outputModel.Name, type, identifier, keywords: "public");
        }
    }

    private static IEnumerable<IGenerationNode> Fields(PassEmitterContext context)
    {
        if (context.Model.Type is RenderPassKindModel.Graphics or RenderPassKindModel.Compute)
        {
            foreach (var shaderModel in context.Model.Shaders.Items)
            {
                yield return FieldExpressionNode($"{shaderModel.Stage}ShaderResourceName", "string",
                    expression: $"\"{context.Class.ToDisplayString()}.{shaderModel.Stage}.glsl\"",
                    keywords: ["public", "const"]);
            }
        }

        yield return FieldNode("_initializationStarted", "bool", keywords: "private");
        yield return FieldExpressionNode("_gl", "Silk.NET.OpenGL.GL", expression: "null!", keywords: "private");

        foreach (var textureModel in context.Textures)
        {
            yield return FieldExpressionNode(textureModel.Id.ToFieldName(), "GLTexture2D",
                expression: "null!", keywords: "private");
        }

        if (context.UsesTextureFramebuffer)
            yield return FieldExpressionNode("_framebuffer", "GLFramebuffer?", expression: "null", keywords: "private");

        for (var i = 0; i < context.StaticSamplers.Count; i++)
        {
            yield return FieldExpressionNode($"_sampler{i}", "GLSampler",
                expression: "null!", keywords: "private");
        }

        if (context.Model.Type is RenderPassKindModel.Graphics or RenderPassKindModel.Compute)
            yield return FieldExpressionNode("_program", "GLShaderProgram", expression: "null!", keywords: "private");

        if (context.Model.Type == RenderPassKindModel.Graphics)
        {
            yield return FieldNode("_vao", "uint", keywords: "private");

            if (context.InputLayout is not null)
            {
                string classType = context.Model.InputLayout!.Class;
                string attributes = string.Join(", ",
                    context.InputLayout.Fields.Select((field, index) =>
                        $"new(location: {index}, components: {ResolveComponents(field.Type)}, normalized: false, " +
                        $"offset: (uint)Marshal.OffsetOf<{classType}>(nameof({classType}.{field.Name})))"));

                yield return FieldExpressionNode("_vertexLayout", "GLVertexLayout",
                    expression: $"new([{attributes}], stride: (uint)Marshal.SizeOf<{classType}>())",
                    keywords: ["private", "static", "readonly"]);
            }
        }

        yield return SpanLineNode();
    }

    private static IEnumerable<IGenerationNode> Methods(PassEmitterContext context)
    {
        yield return InitializePassMethod(context);
        yield return SpanLineNode();
        yield return ExecutePassMethod(context);
        yield return SpanLineNode();
        yield return ResizePassMethod(context);
        yield return SpanLineNode();
        yield return DisposePassMethod(context);
    }

    private static BlockGenerationNode InitializePassMethod(PassEmitterContext context)
    {
        var method = MethodNode(
            "void InitializePass(GLWindowSurface windowSurface, GLGraphicsResourceFactory resourceFactory, Vector2D<uint> frameSize)",
            "public");

        // OpenGL cannot combine the default framebuffer with texture attachments.
        // Direct3D12 permits it, so reject the schema combination explicitly instead
        // of silently rendering to the wrong target.
        if (context.MixesBackBufferAndTextureTargets)
        {
            method.AddLine(
                $"throw new NotSupportedException(\"OpenGL pass '{context.Model.Class}' cannot combine the back buffer with texture render targets.\");");
            return method;
        }

        method.AddLine("_gl = windowSurface.GL;");

        foreach (var textureModel in context.Textures)
        {
            method.AddLine($"{textureModel.Id.ToFieldName()} = new GLTexture2D(_gl, " +
                           $"{ResolveTextureDimension(textureModel.Width, "frameSize.X")}, " +
                           $"{ResolveTextureDimension(textureModel.Height, "frameSize.Y")}, " +
                           $"{GLTextureHelper.ResolveInternalFormat(textureModel.Format)}, " +
                           $"{GLTextureHelper.ResolveArraySize(textureModel)}, " +
                           $"isArray: {GLTextureHelper.ResolveIsArray(textureModel)});");
        }

        for (var i = 0; i < context.StaticSamplers.Count; i++)
        {
            method.AddLine(BuildSamplerCreation($"_sampler{i}", context.StaticSamplers[i]));
        }

        if (context.Model.Type == RenderPassKindModel.Graphics)
        {
            ShaderStageModel? vertexShader = context.Model.Shaders.Items
                .FirstOrDefault(shader => shader.Stage == ShaderStage.Vertex);
            ShaderStageModel? pixelShader = context.Model.Shaders.Items
                .FirstOrDefault(shader => shader.Stage == ShaderStage.Pixel);

            if (vertexShader is null || pixelShader is null)
            {
                method.AddLine("throw new NotSupportedException(\"OpenGL graphics passes require a vertex and a pixel shader.\");");
                return method;
            }

            method.AddLine(
                "_program = new GLShaderProgram(_gl, " +
                $"Encoding.UTF8.GetString(ShaderResources.ReadFromAssembly(GetType().Assembly, {vertexShader.Stage}ShaderResourceName)), " +
                $"Encoding.UTF8.GetString(ShaderResources.ReadFromAssembly(GetType().Assembly, {pixelShader.Stage}ShaderResourceName)));");

            if (context.InputLayout is null)
            {
                method.AddLine("_vao = windowSurface.EmptyVertexArray;");
            }
            else
            {
                method.AddLine("_vao = _gl.CreateVertexArray();");
                method.AddLine("_vertexLayout.ConfigureVertexArray(_gl, _vao);");
            }
        }
        else if (context.Model.Type == RenderPassKindModel.Compute)
        {
            ShaderStageModel? computeShader = context.Model.Shaders.Items
                .FirstOrDefault(shader => shader.Stage == ShaderStage.Compute);

            if (computeShader is null)
            {
                method.AddLine("throw new NotSupportedException(\"OpenGL compute passes require a compute shader.\");");
                return method;
            }

            method.AddLine(
                "_program = new GLShaderProgram(_gl, " +
                "Encoding.UTF8.GetString(ShaderResources.ReadFromAssembly(GetType().Assembly, ComputeShaderResourceName)));");
        }

        method.AddLine("_initializationStarted = true;");
        method.AddLine("((IRenderPass)this).OnInitialized(resourceFactory);");

        return method;
    }

    private static BlockGenerationNode ExecutePassMethod(PassEmitterContext context)
    {
        var method = MethodNode("void ExecutePass()", "public");

        bool isCompute = context.Model.Type == RenderPassKindModel.Compute;

        if (context.Model.Type == RenderPassKindModel.Graphics)
        {
            // Fixed-function state is emitted by the pipeline, which compares each
            // pass against the state left behind by the previous pass.
            method.AddLine("_gl.UseProgram(_program.Handle);");
            method.AddLine("_gl.BindVertexArray(_vao);");

            if (context.HasBackBufferTarget)
            {
                // Bind the window-system framebuffer and restore the standard clip
                // conventions for the back buffer.
                method.AddLine("GLFramebuffer.Unbind(_gl);");
            }
            else if (context.UsesTextureFramebuffer)
            {
                // Texture targets can be pass-local resources, pipeline textures or
                // outputs of earlier passes, so resolve the attachments every frame.
                string colorAttachments = string.Join(", ",
                    context.ColorTargetReferences.Select(reference => reference.GetIdentifier()));
                string depthAttachment = context.DepthTargetReference is { } depthReference
                    ? depthReference.GetIdentifier()
                    : "null";

                method.AddLine($"_framebuffer = GLFramebuffer.Ensure(_framebuffer, _gl, [{colorAttachments}], {depthAttachment});");
                method.AddLine("_framebuffer.Bind();");
            }
        }
        else if (isCompute)
        {
            method.AddLine("_gl.UseProgram(_program.Handle);");
        }

        EmitResourceBindings(method, context);
        method.AddNode(EmptyLineNode());

        string recorderArguments = context.Model.Type == RenderPassKindModel.Graphics
            ? context.InputLayout is not null ? "_gl, _vao, _vertexLayout" : "_gl, _vao"
            : "_gl";

        method.AddLine($"GLCommandRecorder commandRecorder = new({recorderArguments});");

        if (!isCompute)
        {
            bool hasClears = false;
            foreach (var targetModel in context.Model.Targets.Items)
            {
                switch (targetModel)
                {
                    case ColorTargetModel { ClearColor: { Length: 4 } clearColor }:
                        method.AddLine(
                            $"commandRecorder.ClearColorTarget(Targets.{targetModel.Resource}, " +
                            $"new Vector4D<float>({string.Join(", ", clearColor.Select(FormatFloat))}));");
                        hasClears = true;
                        break;

                    case DepthStencilTargetModel depthStencilTarget:
                    {
                        string slot = $"Targets.{depthStencilTarget.Resource}";

                        if (depthStencilTarget is { ClearDepth: { } clearDepth, ClearStencil: { } clearStencil })
                        {
                            method.AddLine($"commandRecorder.ClearDepthStencilTarget({slot}, {FormatFloat(clearDepth)}, {clearStencil});");
                            hasClears = true;
                        }
                        else if (depthStencilTarget.ClearDepth is { } depth)
                        {
                            method.AddLine($"commandRecorder.ClearDepthTarget({slot}, {FormatFloat(depth)});");
                            hasClears = true;
                        }
                        else if (depthStencilTarget.ClearStencil is { } stencil)
                        {
                            method.AddLine($"commandRecorder.ClearStencilTarget({slot}, {stencil});");
                            hasClears = true;
                        }

                        break;
                    }
                }
            }

            if (hasClears)
                method.AddNode(EmptyLineNode());
        }

        method.AddLine(context.CanCallExecuteDirectly
            ? "this.Execute<GLCommandRecorder>(commandRecorder);"
            : "((IRenderPass)this).Execute<GLCommandRecorder>(commandRecorder);");

        // The OpenGL backend does not track resource states like Direct3D12, so a
        // conservative barrier after a pass with UAVs makes writes visible to the next
        // pass. Compute passes always use one because their SSBO/image writes are common.
        if (isCompute || context.HasUavBindings)
            method.AddLine("_gl.MemoryBarrier(Silk.NET.OpenGL.MemoryBarrierMask.AllBarrierBits);");

        if (context.UsesTextureFramebuffer)
            method.AddLine("GLFramebuffer.Unbind(_gl);");

        return method;
    }

    private static void EmitResourceBindings(BlockGenerationNode method, PassEmitterContext context)
    {
        foreach (var parameter in context.DescriptorLayout.RootParameters)
        {
            if (parameter.RootDescriptor is not { BindingType: ShaderBindingType.ConstantBuffer } rootDescriptor)
                continue;

            string identifier = context.Resolve(parameter.BaseResource!).GetIdentifier();
            method.AddLine(
                $"_gl.BindBufferBase(Silk.NET.OpenGL.BufferTargetARB.UniformBuffer, " +
                $"{rootDescriptor.RootBaseRegister}, {identifier}.Handle);");
        }

        if (context.BindingMap is { Samplers.Length: > 0 } bindingMap)
        {
            // The build task assigned one texture unit per texture/sampler pair and
            // rewrote the GLSL bindings to match.
            foreach (CombinedSamplerBinding binding in bindingMap.Samplers)
            {
                ResourceReference reference = context.Resolve(binding.Texture);
                method.AddLine($"_gl.BindTextureUnit({binding.Unit}, {reference.GetIdentifier()}.Handle);");

                if (binding.Sampler.Length > 0)
                {
                    int samplerIndex = context.GetStaticSamplerIndex(binding.Sampler);
                    method.AddLine($"_gl.BindSampler({binding.Unit}, _sampler{samplerIndex}.Handle);");
                }
                else
                {
                    // Texture used without sampling (for example texelFetch): drop any
                    // sampler object left on this unit from a previous pass.
                    method.AddLine($"_gl.BindSampler({binding.Unit}, 0);");
                }
            }
        }
        else
        {
            // Design-time fallback when the shader binding map is not available.
            List<int> textureUnits = [];
            foreach (var range in context.DescriptorLayout.TableParameter.TableRange)
            {
                if (range.BindingType != ShaderBindingType.ShaderResource) continue;

                for (var i = 0; i < range.Resources.Count; i++)
                {
                    ResourceReference reference = context.Resolve(range.Resources[i]);
                    if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray)) continue;

                    int unit = range.RangeBaseRegister + i;
                    textureUnits.Add(unit);

                    method.AddLine($"_gl.BindTextureUnit({unit}, {reference.GetIdentifier()}.Handle);");
                }
            }

            if (textureUnits.Count > 0 && context.StaticSamplers.Count > 0)
            {
                foreach (int unit in textureUnits)
                    method.AddLine($"_gl.BindSampler({unit}, _sampler0.Handle);");
            }
        }

        if (context.BindingMap is { Buffers.Length: > 0 } bufferBindingMap)
        {
            // The build task assigned every structured buffer its own binding point and
            // rewrote the GLSL bindings to match.
            foreach (StorageBufferBinding binding in bufferBindingMap.Buffers)
            {
                ResourceReference reference = context.Resolve(binding.Resource);
                method.AddLine(
                    $"_gl.BindBufferBase(Silk.NET.OpenGL.BufferTargetARB.ShaderStorageBuffer, " +
                    $"{binding.Unit}, {reference.GetIdentifier()}.BufferHandle);");
            }
        }
        else
        {
            foreach (var range in context.DescriptorLayout.TableParameter.TableRange)
            {
                if (range.BindingType is not (ShaderBindingType.ShaderResource or ShaderBindingType.UnorderedAccess))
                    continue;

                for (var i = 0; i < range.Resources.Count; i++)
                {
                    ResourceReference reference = context.Resolve(range.Resources[i]);
                    if (reference.Kind is not (ResourceKind.StructuredBuffer or ResourceKind.RWStructuredBuffer))
                        continue;

                    int unit = range.RangeBaseRegister + i;
                    method.AddLine(
                        $"_gl.BindBufferBase(Silk.NET.OpenGL.BufferTargetARB.ShaderStorageBuffer, " +
                        $"{unit}, {reference.GetIdentifier()}.BufferHandle);");
                }
            }
        }

        if (context.BindingMap is { Images.Length: > 0 } imageBindingMap)
        {
            // The build task assigned every unordered-access texture its own image unit
            // and rewrote the GLSL image declarations to match.
            foreach (ImageBinding binding in imageBindingMap.Images)
                EmitImageBinding(method, context, binding.Unit, binding.Resource, binding.Access);
        }
        else
        {
            // Design-time fallback when the shader binding map is not available.
            foreach (var range in context.DescriptorLayout.TableParameter.TableRange)
            {
                if (range.BindingType != ShaderBindingType.UnorderedAccess) continue;

                for (var i = 0; i < range.Resources.Count; i++)
                {
                    ResourceReference reference = context.Resolve(range.Resources[i]);
                    if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray)) continue;

                    EmitImageBinding(method, context, range.RangeBaseRegister + i,
                        range.Resources[i], UavAccessModel.ReadWrite);
                }
            }
        }
    }

    private static void EmitImageBinding(
        BlockGenerationNode method,
        PassEmitterContext context,
        int unit,
        string resource,
        UavAccessModel access)
    {
        ResourceReference reference = context.Resolve(resource);
        string identifier = reference.GetIdentifier();
        string layered = reference.Kind == ResourceKind.Texture2DArray ? "true" : "false";
        string accessMode = access switch
        {
            UavAccessModel.Read => "ReadOnly",
            UavAccessModel.Write => "WriteOnly",
            _ => "ReadWrite"
        };

        method.AddLine(
            $"_gl.BindImageTexture({unit}, {identifier}.Handle, 0, {layered}, 0, " +
            $"Silk.NET.OpenGL.BufferAccessARB.{accessMode}, {identifier}.InternalFormat);");
    }

    private static BlockGenerationNode ResizePassMethod(PassEmitterContext context)
    {
        var method = MethodNode("void ResizePass(uint width, uint height)", "public");

        if (context.UsesTextureFramebuffer)
        {
            // The framebuffer is recreated lazily from the current target properties.
            method.AddLine("_framebuffer?.Dispose();");
            method.AddLine("_framebuffer = null;");
        }

        foreach (var textureModel in context.ResizableTextures)
        {
            method.AddLine($"{textureModel.Id.ToFieldName()}.Dispose();");
            method.AddLine($"{textureModel.Id.ToFieldName()} = new GLTexture2D(_gl, " +
                           $"{ResolveTextureDimension(textureModel.Width, "width")}, " +
                           $"{ResolveTextureDimension(textureModel.Height, "height")}, " +
                           $"{GLTextureHelper.ResolveInternalFormat(textureModel.Format)}, " +
                           $"{GLTextureHelper.ResolveArraySize(textureModel)}, " +
                           $"isArray: {GLTextureHelper.ResolveIsArray(textureModel)});");
        }

        method.AddLine("((IRenderPass)this).OnResized(width, height);");

        return method;
    }

    private static BlockGenerationNode DisposePassMethod(PassEmitterContext context)
    {
        var method = MethodNode("void DisposePass()", "public");

        if (context.Model.Type is RenderPassKindModel.Graphics or RenderPassKindModel.Compute)
        {
            method.AddLine("_program?.Dispose();");

            if (context.Model.Type == RenderPassKindModel.Graphics && context.InputLayout is not null)
                method.AddLine("if (_vao != 0) _gl.DeleteVertexArray(_vao);");
        }

        for (var i = 0; i < context.StaticSamplers.Count; i++)
            method.AddLine($"_sampler{i}?.Dispose();");

        if (context.UsesTextureFramebuffer)
            method.AddLine("_framebuffer?.Dispose();");

        foreach (var textureModel in context.Textures)
            method.AddLine($"{textureModel.Id.ToFieldName()}?.Dispose();");

        method.AddLine("if (_initializationStarted) ((IRenderPass)this).OnDisposed();");
        return method;
    }

    private static string ResolveTextureDimension(int? value, string frameSizeExpression) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? frameSizeExpression;

    private static string BuildSamplerCreation(string field, StaticSamplerResourceModel sampler)
    {
        (bool minLinear, bool magLinear, bool mipLinear, bool comparison, bool anisotropic) = sampler.Filter switch
        {
            SamplerFilterModel.MinMagMipPoint => (false, false, false, false, false),
            SamplerFilterModel.MinMagPointMipLinear => (false, false, true, false, false),
            SamplerFilterModel.MinPointMagLinearMipPoint => (false, true, false, false, false),
            SamplerFilterModel.MinPointMagMipLinear => (false, true, true, false, false),
            SamplerFilterModel.MinLinearMagMipPoint => (true, false, false, false, false),
            SamplerFilterModel.MinLinearMagPointMipLinear => (true, false, true, false, false),
            SamplerFilterModel.MinMagLinearMipPoint => (true, true, false, false, false),
            SamplerFilterModel.MinMagMipLinear => (true, true, true, false, false),
            SamplerFilterModel.Anisotropic => (true, true, true, false, true),
            SamplerFilterModel.ComparisonMinMagMipPoint => (false, false, false, true, false),
            SamplerFilterModel.ComparisonMinMagPointMipLinear => (false, false, true, true, false),
            SamplerFilterModel.ComparisonMinPointMagLinearMipPoint => (false, true, false, true, false),
            SamplerFilterModel.ComparisonMinPointMagMipLinear => (false, true, true, true, false),
            SamplerFilterModel.ComparisonMinLinearMagMipPoint => (true, false, false, true, false),
            SamplerFilterModel.ComparisonMinLinearMagPointMipLinear => (true, false, true, true, false),
            SamplerFilterModel.ComparisonMinMagLinearMipPoint => (true, true, false, true, false),
            SamplerFilterModel.ComparisonMinMagMipLinear => (true, true, true, true, false),
            SamplerFilterModel.ComparisonAnisotropic => (true, true, true, true, true),
            _ => throw new ArgumentOutOfRangeException(nameof(sampler.Filter), sampler.Filter, null)
        };

        string minFilter = (minLinear, mipLinear) switch
        {
            (false, false) => "Silk.NET.OpenGL.TextureMinFilter.NearestMipmapNearest",
            (false, true) => "Silk.NET.OpenGL.TextureMinFilter.NearestMipmapLinear",
            (true, false) => "Silk.NET.OpenGL.TextureMinFilter.LinearMipmapNearest",
            (true, true) => "Silk.NET.OpenGL.TextureMinFilter.LinearMipmapLinear"
        };
        string magFilter = magLinear
            ? "Silk.NET.OpenGL.TextureMagFilter.Linear"
            : "Silk.NET.OpenGL.TextureMagFilter.Nearest";

        return $"{field} = new GLSampler(_gl, " +
               $"{minFilter}, {magFilter}, " +
               $"{ResolveSamplerWrap(sampler.AddressU)}, {ResolveSamplerWrap(sampler.AddressV)}, {ResolveSamplerWrap(sampler.AddressW)}, " +
               $"{(comparison ? "Silk.NET.OpenGL.TextureCompareMode.CompareRefToTexture" : "Silk.NET.OpenGL.TextureCompareMode.None")}, " +
               $"{ResolveSamplerCompareFunc(sampler.ComparisonFunc)}, " +
               $"{ResolveSamplerBorderColor(sampler.BorderColor)}, " +
               $"{FormatFloat(sampler.MinLOD)}, {FormatFloat(sampler.MaxLOD)}, {FormatFloat(sampler.MipLODBias)}, " +
               $"{FormatFloat(anisotropic ? sampler.MaxAnisotropy : 1u)});";
    }

    private static string ResolveSamplerWrap(TextureAddressModeModel mode) => mode switch
    {
        TextureAddressModeModel.Wrap => "Silk.NET.OpenGL.TextureWrapMode.Repeat",
        TextureAddressModeModel.Mirror => "Silk.NET.OpenGL.TextureWrapMode.MirroredRepeat",
        TextureAddressModeModel.Clamp => "Silk.NET.OpenGL.TextureWrapMode.ClampToEdge",
        TextureAddressModeModel.Border => "Silk.NET.OpenGL.TextureWrapMode.ClampToBorder",
        TextureAddressModeModel.MirrorOnce => "Silk.NET.OpenGL.TextureWrapMode.MirrorClampToEdge",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
    };

    private static string ResolveSamplerCompareFunc(ComparisonFuncModel function) => function switch
    {
        ComparisonFuncModel.Never => "Silk.NET.OpenGL.GLEnum.Never",
        ComparisonFuncModel.Less => "Silk.NET.OpenGL.GLEnum.Less",
        ComparisonFuncModel.Equal => "Silk.NET.OpenGL.GLEnum.Equal",
        ComparisonFuncModel.LessEqual => "Silk.NET.OpenGL.GLEnum.Lequal",
        ComparisonFuncModel.Greater => "Silk.NET.OpenGL.GLEnum.Greater",
        ComparisonFuncModel.NotEqual => "Silk.NET.OpenGL.GLEnum.Notequal",
        ComparisonFuncModel.GreaterEqual => "Silk.NET.OpenGL.GLEnum.Gequal",
        ComparisonFuncModel.Always => "Silk.NET.OpenGL.GLEnum.Always",
        _ => throw new ArgumentOutOfRangeException(nameof(function), function, null)
    };

    private static string ResolveSamplerBorderColor(SamplerBorderColorModel color) => color switch
    {
        SamplerBorderColorModel.TransparentBlack => "new Vector4(0F, 0F, 0F, 0F)",
        SamplerBorderColorModel.OpaqueBlack => "new Vector4(0F, 0F, 0F, 1F)",
        SamplerBorderColorModel.OpaqueWhite => "new Vector4(1F, 1F, 1F, 1F)",
        _ => throw new ArgumentOutOfRangeException(nameof(color), color, null)
    };

    private static string FormatFloat(float value) => value.ToString("R", CultureInfo.InvariantCulture) + "F";

    private static int ResolveComponents(string type) => type switch
    {
        "float" => 1,
        "float2" => 2,
        "float3" => 3,
        "float4" => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    private sealed class PassEmitterContext
    {
        public RenderPassModel Model { get; }

        public INamedTypeSymbol Class { get; }

        public bool CanCallExecuteDirectly { get; }

        public ColorTargetModel? BackBufferTarget { get; }

        public DescriptorLayout DescriptorLayout { get; }

        public IReadOnlyDictionary<string, ResourceReference> References { get; }

        public InputLayoutModel? InputLayout { get; }

        public List<TextureResourceModel> Textures { get; }

        public List<TextureResourceModel> ResizableTextures { get; }

        public List<StaticSamplerResourceModel> StaticSamplers { get; }

        /// <summary>Color target references in target-handle order.</summary>
        public List<ResourceReference> ColorTargetReferences { get; }

        public ResourceReference? DepthTargetReference { get; }

        public bool UsesTextureFramebuffer =>
            ColorTargetReferences.Count > 0 || DepthTargetReference is not null;

        public bool HasBackBufferTarget => BackBufferTarget is not null;

        public bool MixesBackBufferAndTextureTargets =>
            HasBackBufferTarget && UsesTextureFramebuffer;

        /// <summary>Whether any shader stage binds an unordered-access resource.</summary>
        public bool HasUavBindings { get; }

        public GLBindingMap? BindingMap { get; }

        public PassEmitterContext(
            RenderPassModel model,
            GeneratorRunningContext runningContext,
            GLBindingMap? bindingMap)
        {
            BindingMap = bindingMap;
            var renderPassInterface = runningContext.GetSymbol("Beehive.Framework.Rendering.IRenderPass");
            var executeMethod = renderPassInterface.GetMembers("Execute").OfType<IMethodSymbol>().FirstOrDefault();

            Model = model;
            Class = runningContext.GetSymbol(model.Class);
            CanCallExecuteDirectly = Class.IsPublicImplicitImplementation(executeMethod);
            DescriptorLayout = DescriptorLayout.Build(model);
            References = ResourceReference.BuildLookup(model);
            InputLayout = model.InputLayout is not null && !string.IsNullOrEmpty(model.InputLayout.Class)
                ? InputLayoutModel.Parse(runningContext.GetSymbol(model.InputLayout.Class), runningContext.GetNumericsSymbols(), runningContext.CancellationToken)
                : null;

            Textures = [.. model.Resources.Items.OfType<TextureResourceModel>()];
            ResizableTextures = [.. Textures.Where(GLTextureHelper.ShouldResize)];
            StaticSamplers = [.. model.Resources.Items.OfType<StaticSamplerResourceModel>()];

            // Covers both RW structured buffers and UAV textures. The access hint is
            // ignored here: an unnecessary barrier is cheaper than a missing one.
            HasUavBindings = model.Shaders.Items
                .Where(stage => stage.Bindings is not null)
                .SelectMany(stage => stage.Bindings!.Items)
                .Any(binding => binding.BindingType == ShaderBindingType.UnorderedAccess);

            ColorTargetReferences = [];
            foreach (var colorTarget in model.Targets.ColorTargets)
            {
                ResourceReference reference = Resolve(colorTarget.Resource);

                // The back buffer is bound as the default framebuffer instead.
                if (reference.Kind == ResourceKind.BackBuffer) continue;

                if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray))
                    throw new InvalidOperationException(
                        $"Color target '{colorTarget.Resource}' of pass '{model.Class}' is not a texture or the back buffer.");

                ColorTargetReferences.Add(reference);
            }

            if (model.Targets.DepthStencilTarget is { } depthStencilTarget)
            {
                ResourceReference reference = Resolve(depthStencilTarget.Resource);

                if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray))
                    throw new InvalidOperationException(
                        $"Depth-stencil target '{depthStencilTarget.Resource}' of pass '{model.Class}' is not a texture.");

                DepthTargetReference = reference;
            }

            var backBufferName = model.Parameters.BackBuffer?.Name;
            BackBufferTarget = backBufferName is not null
                ? model.Targets.ColorTargets.FirstOrDefault(target => target.Resource == backBufferName)
                : null;
        }

        public ResourceReference Resolve(string reference) => References.TryGetValue(reference, out ResourceReference? resourceReference)
            ? resourceReference
            : throw new InvalidOperationException($"Resource '{reference}' is not declared by the pass '{Model.Class}'.");

        public int GetStaticSamplerIndex(string id)
        {
            int index = StaticSamplers.FindIndex(sampler => string.Equals(sampler.Id, id, StringComparison.Ordinal));

            return index >= 0
                ? index
                : throw new InvalidOperationException($"Static sampler '{id}' is not declared by the pass '{Model.Class}'.");
        }
    }
}
