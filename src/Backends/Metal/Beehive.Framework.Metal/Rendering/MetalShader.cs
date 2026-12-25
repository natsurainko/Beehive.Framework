using System.Reflection;
using System.Xml.Linq;
using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Metal.Rendering.Buffers;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering;

internal sealed class MetalShader : IDisposable
{
    private readonly record struct VertexInput(string Semantic, nuint Index);

    private sealed class Binding(MetalRegister register, int slot, nuint index, object resource)
    {
        public MetalRegister Register { get; } = register;
        public int Slot { get; } = slot;
        public nuint Index { get; } = index;
        public object Resource { get; } = resource;
        public MTLTexture Texture { get; set; }

        public string Kind => Resource switch
        {
            IMetalBuffer => "buffer",
            MetalTexture => "texture",
            MetalSampler => "sampler",
            _ => throw new InvalidOperationException("Unknown Metal shader resource.")
        };
    }

    private readonly string _name;
    private readonly Binding[] _bindings;
    private readonly VertexInput[] _vertexInputs;
    private readonly Binding[] _textureBindings;
    private bool _disposed;

    public MTLFunction Function { get; }
    public MTLSize Threads { get; }

    public MetalShader(MTLDevice device, Assembly assembly, string name, MetalBinding[] bindings)
    {
        _name = name;

        using var metadata = OpenResource(assembly, name + ".msl.xml");
        var root = XDocument.Load(metadata).Element("MetalShader")
            ?? throw new InvalidDataException($"Invalid Metal shader metadata for {name}.");
        string entryPoint = (string?)root.Attribute("EntryPoint")
            ?? throw new InvalidDataException($"No entry point for {name}.");

        if (root.Element("Threads") is { } size)
        {
            Threads = new MTLSize((uint)size.Attribute("X")!, (uint)size.Attribute("Y")!, (uint)size.Attribute("Z")!);
        }

        _vertexInputs = root.Elements("VertexInput")
            .Select(input => new VertexInput((string)input.Attribute("Semantic")!, (uint)input.Attribute("Index")!))
            .ToArray();
        _bindings = ReadBindings(root, bindings);
        _textureBindings = _bindings.Where(binding => binding.Resource is MetalTexture).ToArray();

        using var reader = new StreamReader(OpenResource(assembly, name + ".msl"));
        using var source = new NSString(reader.ReadToEnd());
        // SPIRV-Cross uses MMmmpp; Metal packs the major and minor into two 16-bit fields.
        const uint version = MetalShaderAbi.MslVersion;
        using var options = new MTLCompileOptions
        {
            LanguageVersion = (MTLLanguageVersion)((version / 10000 << 16) | (version / 100 % 100))
        };
        using var library = device.MakeLibrary(source, options, out var error);
        if (library.IsNull)
            throw new InvalidOperationException($"Compiling {name}.msl failed: {MetalDiagnostics.Describe(error)}");

        using var functionName = new NSString(entryPoint);
        Function = library.MakeFunction(functionName);
        if (Function.IsNull)
            throw new InvalidOperationException($"Function '{entryPoint}' not found in {name}.msl.");
    }

    private static Stream OpenResource(Assembly assembly, string name)
        => assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Missing Metal shader resource '{name}' in '{assembly.GetName().Name}'.");

    private Binding[] ReadBindings(XElement metadata, MetalBinding[] bindings)
    {
        List<Binding> resolved = [];
        foreach (var element in metadata.Elements("Binding"))
        {
            var register = Enum.Parse<MetalRegister>((string)element.Attribute("Type")!);
            int slot = (int)element.Attribute("Slot")!;
            string kind = (string)element.Attribute("Kind")!;
            var binding = Array.Find(bindings, candidate => candidate.Type == register && candidate.Slot == slot);
            bool matches = kind switch
            {
                "buffer" => binding.Resource is IMetalBuffer,
                "texture" => binding.Resource is MetalTexture,
                "sampler" => binding.Resource is MetalSampler,
                _ => false
            };
            if (!matches)
                throw new InvalidDataException($"{_name}: no Metal {kind} binding for {register}{slot}.");

            resolved.Add(new Binding(register, slot, (uint)element.Attribute("Index")!, binding.Resource!));
        }
        return resolved.ToArray();
    }

    public void ConfigureVertices(MTLRenderPipelineDescriptor pipeline, MetalVertexAttribute[] fields, nuint stride)
    {
        if (_vertexInputs.Length == 0) return;

        using var descriptor = new MTLVertexDescriptor();
        foreach (var input in _vertexInputs)
        {
            if (input.Index >= MetalShaderAbi.MaxVertexAttributes)
                throw new InvalidDataException($"{_name}: invalid Metal attribute index {input.Index} for {input.Semantic}.");

            var field = Array.Find(fields, candidate =>
                string.Equals(candidate.Semantic, input.Semantic, StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate.Semantic, input.Semantic + "0", StringComparison.OrdinalIgnoreCase));
            if (field.Format == MTLVertexFormat.Invalid)
                throw new InvalidDataException($"{_name}: attribute[{input.Index}] '{input.Semantic}' is missing from the vertex layout " +
                    $"[{string.Join(", ", fields.Select(field => field.Semantic))}].");

            var attribute = descriptor.Attributes[input.Index];
            attribute.Format = field.Format;
            attribute.Offset = field.Offset;
            attribute.BufferIndex = MetalShaderAbi.VertexBufferSlot;
        }

        // Only reflected inputs are bound; the stride still includes unused fields.
        var layout = descriptor.Layouts[MetalShaderAbi.VertexBufferSlot];
        layout.Stride = stride;
        layout.StepRate = 1;
        layout.StepFunction = MTLVertexStepFunction.PerVertex;
        pipeline.VertexDescriptor = descriptor;
    }

    public string DescribeBindings() => _bindings.Length == 0 ? "none" :
        string.Join(", ", _bindings.Select(binding => $"{binding.Kind}[{binding.Index}]={binding.Register}{binding.Slot}"));

    public string DescribeInputs() => _vertexInputs.Length == 0 ? "none" :
        string.Join(", ", _vertexInputs.Select(input => $"[{input.Index}] {input.Semantic}"));

    public void PrepareTextures(MTLCommandBuffer commandBuffer)
    {
        // Depth copies must finish encoding before a render or compute encoder opens.
        foreach (var binding in _textureBindings)
        {
            binding.Texture = ((MetalTexture)binding.Resource).ShaderTexture(commandBuffer);
        }
    }

    public void Bind(MTLRenderCommandEncoder encoder, MTLRenderStages stage)
    {
        bool isVertexStage = stage == MTLRenderStages.Vertex;
        foreach (var binding in _bindings)
        {
            switch (binding.Resource)
            {
                case IMetalBuffer buffer:
                    if (isVertexStage)
                        encoder.SetVertexBuffer(buffer.Buffer, 0, binding.Index);
                    else
                        encoder.SetFragmentBuffer(buffer.Buffer, 0, binding.Index);
                    break;
                case MetalTexture:
                    if (isVertexStage)
                        encoder.SetVertexTexture(binding.Texture, binding.Index);
                    else
                        encoder.SetFragmentTexture(binding.Texture, binding.Index);
                    break;
                case MetalSampler sampler:
                    if (isVertexStage)
                        encoder.SetVertexSamplerState(sampler.State, binding.Index);
                    else
                        encoder.SetFragmentSamplerState(sampler.State, binding.Index);
                    break;
            }
        }
    }

    public void Bind(MTLComputeCommandEncoder encoder)
    {
        foreach (var binding in _bindings)
        {
            switch (binding.Resource)
            {
                case IMetalBuffer buffer:
                    encoder.SetBuffer(buffer.Buffer, 0, binding.Index);
                    break;
                case MetalTexture:
                    encoder.SetTexture(binding.Texture, binding.Index);
                    break;
                case MetalSampler sampler:
                    encoder.SetSamplerState(sampler.State, binding.Index);
                    break;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        Function.Dispose();
    }
}
