using System.Reflection;
using System.Text;
using Beehive.Framework.Metal.Graphics;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering;

public sealed partial class MetalPass
{
    public static MetalPass Graphics(
        MTLDevice device,
        Assembly assembly,
        string name,
        MetalColorTarget[] colors,
        MetalDepthTarget? depth,
        MetalBinding[]? vertex,
        MetalBinding[]? fragment,
        MetalVertexAttribute[] attributes,
        nuint stride)
    {
        if (vertex is null)
            throw new NotSupportedException($"Metal graphics pass {name} requires a vertex shader.");
        if (colors.Length == 0 && !depth.HasValue)
            throw new NotSupportedException($"Metal graphics pass {name} requires an attachment.");

        var pass = new MetalPass(colors, depth);
        try
        {
            pass._vertexShader = new MetalShader(device, assembly, name + ".Vertex", vertex);
            if (fragment is not null)
                pass._fragmentShader = new MetalShader(device, assembly, name + ".Pixel", fragment);

            using var label = new NSString(name);
            using var descriptor = new MTLRenderPipelineDescriptor
            {
                Label = label,
                VertexFunction = pass._vertexShader.Function,
                RasterSampleCount = 1,
                IsRasterizationEnabled = true
            };
            if (pass._fragmentShader is not null)
                descriptor.FragmentFunction = pass._fragmentShader.Function;

            pass._vertexShader.ConfigureVertices(descriptor, attributes, stride);
            for (int i = 0; i < colors.Length; i++)
            {
                var attachment = descriptor.ColorAttachments[(nuint)i];
                attachment.PixelFormat = colors[i].Texture.Format;
            }

            if (depth is { } target)
            {
                descriptor.DepthAttachmentPixelFormat = target.Texture.Format;
                if (target.Texture.HasStencil)
                    descriptor.StencilAttachmentPixelFormat = target.Texture.Format;

                using var depthStencil = new MTLDepthStencilDescriptor
                {
                    DepthCompareFunction = MTLCompareFunction.Less,
                    IsDepthWriteEnabled = true
                };
                pass._depthStencilState = device.MakeDepthStencilState(depthStencil);
                if (pass._depthStencilState.IsNull)
                    throw new InvalidOperationException($"Cannot create Metal depth state for {name}.");
            }

            pass._renderPipelineState = device.MakeRenderPipelineState(descriptor, out var error);
            if (pass._renderPipelineState.IsNull)
                throw new InvalidOperationException($"Metal graphics pipeline {name}: {MetalDiagnostics.Describe(error)}\n" +
                    pass.DescribePipeline(descriptor, attributes, stride));

            return pass;
        }
        catch
        {
            pass.Dispose();
            throw;
        }
    }

    public static MetalPass Compute(MTLDevice device, Assembly assembly, string name, MetalBinding[]? bindings)
    {
        if (bindings is null)
            throw new NotSupportedException($"Metal compute pass {name} requires a compute shader.");

        var pass = new MetalPass([], null);
        try
        {
            var shader = new MetalShader(device, assembly, name + ".Compute", bindings);
            pass._computeShader = shader;
            var threads = shader.Threads;
            if (threads.Width == 0 || threads.Height == 0 || threads.Depth == 0)
                throw new InvalidDataException($"Missing Metal compute threadgroup size for {name}.");

            pass._computePipelineState = device.MakeComputePipelineState(shader.Function, out var error);
            if (pass._computePipelineState.IsNull)
                throw new InvalidOperationException($"Metal compute pipeline {name}: {MetalDiagnostics.Describe(error)}\n" +
                    $"  CS: {shader.Function.Name} ({shader.Function.FunctionType}); " +
                    $"threads=[{threads.Width}, {threads.Height}, {threads.Depth}]; bindings: {shader.DescribeBindings()}");

            return pass;
        }
        catch
        {
            pass.Dispose();
            throw;
        }
    }

    // Describe the descriptor actually submitted to Metal, while it is still alive.
    private string DescribePipeline(MTLRenderPipelineDescriptor pipeline, MetalVertexAttribute[] fields, nuint stride)
    {
        static string DescribeFunction(MTLFunction function) => function.IsNull ? "nil" : $"{function.Name} ({function.FunctionType})";

        var text = new StringBuilder();
        text.AppendLine($"  VS: {DescribeFunction(pipeline.VertexFunction)}; bindings: {_vertexShader!.DescribeBindings()}");
        text.AppendLine($"  PS: {DescribeFunction(pipeline.FragmentFunction)}; bindings: {_fragmentShader?.DescribeBindings() ?? "none"}");
        text.AppendLine($"  RasterSampleCount={pipeline.RasterSampleCount}, RasterizationEnabled={(bool)pipeline.IsRasterizationEnabled}, Topology={pipeline.InputPrimitiveTopology}");
        for (int i = 0; i < _colorTargets.Length; i++)
        {
            var attachment = pipeline.ColorAttachments[(nuint)i];
            text.AppendLine($"  Color[{i}]={attachment.PixelFormat}, WriteMask={attachment.WriteMask}, Blend={(bool)attachment.IsBlendingEnabled}");
        }
        text.AppendLine($"  Depth={pipeline.DepthAttachmentPixelFormat}, Stencil={pipeline.StencilAttachmentPixelFormat}");
        text.AppendLine($"  Vertex inputs: {_vertexShader.DescribeInputs()}");
        text.AppendLine($"  C# layout: stride={stride}; " + string.Join(", ", fields.Select(field => $"{field.Semantic} {field.Format}@{field.Offset}")));

        var vertex = pipeline.VertexDescriptor;
        if (vertex.IsNull) return text.Append("  VertexDescriptor=nil").ToString();

        var layout = vertex.Layouts[MetalShaderAbi.VertexBufferSlot];
        text.AppendLine($"  Layout[{MetalShaderAbi.VertexBufferSlot}]: stride={layout.Stride}, step={layout.StepFunction}, rate={layout.StepRate}");
        for (nuint slot = 0; slot < MetalShaderAbi.MaxVertexAttributes; slot++)
        {
            var attribute = vertex.Attributes[slot];
            if (attribute.IsNull || attribute.Format == MTLVertexFormat.Invalid) continue;

            text.AppendLine($"  Attribute[{slot}]: {attribute.Format}, offset={attribute.Offset}, buffer={attribute.BufferIndex}");
        }
        return text.ToString().TrimEnd();
    }
}
