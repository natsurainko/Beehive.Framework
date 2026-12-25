using System.Diagnostics;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using static Beehive.Framework.BuildTasks.Tasks.MetalSpirvCross;
using Task = Microsoft.Build.Utilities.Task;

namespace Beehive.Framework.BuildTasks.Tasks;

/// <summary>Compiles pass HLSL to MSL and emits stage-specific binding metadata.</summary>
public sealed class CompileMetalPassShadersTask : Task
{
    [Required]
    public ITaskItem[] Sources { get; set; } = [];

    [Required]
    public string ProjectDirectory { get; set; } = "";

    [Required]
    public string OutputDirectory { get; set; } = "";

    [Required]
    public string DxcPath { get; set; } = "";

    [Required]
    public string SpirvCrossLibrary { get; set; } = "";

    public ITaskItem[] IncludeDirectories { get; set; } = [];

    public string ShaderModel { get; set; } = "6_0";

    [Output]
    public ITaskItem[] CompiledShaders { get; set; } = [];

    [Output]
    public ITaskItem[] IntermediateFiles { get; set; } = [];

    // Encode b/t/u/s in separate SPIR-V binding ranges before remapping into the
    // independent Metal buffer/texture/sampler namespaces. DXC uses space0 here.
    private const uint RegisterRange = 256;

    private static readonly (string Element, string Stage, string Profile, ExecutionModel Model)[] Stages =
    [
        ("VertexShader", "Vertex", "vs", ExecutionModel.Vertex),
        ("PixelShader", "Pixel", "ps", ExecutionModel.Fragment),
        ("ComputeShader", "Compute", "cs", ExecutionModel.Compute)
    ];
    private static readonly (ResourceType Type, string Kind, uint Limit)[] ResourceTypes =
    [
        (ResourceType.UniformBuffer, "buffer", MetalShaderAbi.MaxBufferBindings),
        (ResourceType.StorageBuffer, "buffer", MetalShaderAbi.MaxBufferBindings),
        (ResourceType.SeparateImage, "texture", 128),
        (ResourceType.StorageImage, "texture", 128),
        (ResourceType.SeparateSampler, "sampler", 16)
    ];

    public override bool Execute()
    {
        try
        {
            var output = ResolvePath(OutputDirectory);
            Directory.CreateDirectory(output);
            LoadLibrary(SpirvCrossLibrary.Contains("/") ? ResolvePath(SpirvCrossLibrary) : SpirvCrossLibrary);
            var compiled = new List<ITaskItem>();
            var intermediate = new List<ITaskItem>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in Sources)
            {
                string passPath = ResolvePath(source.ItemSpec);
                var root = XDocument.Load(passPath).Root;
                if (root?.Name.LocalName != "RenderPass") throw new InvalidDataException($"Expected RenderPass in {passPath}.");
                var ns = root.Name.Namespace;
                var shaders = root.Element(ns + "RenderPass.Shaders");
                if (shaders is null) continue;
                string className = (string?)root.Attribute("Class") is { } name ? name.Trim().TrimGlobalPrefix() : "";
                if (string.IsNullOrEmpty(className) || className.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    className.Contains("/") || className.Contains("\\"))
                    throw new InvalidDataException($"Invalid RenderPass Class in {passPath}.");

                var vertexOutputs = new Dictionary<string, uint>();
                foreach (var (element, stage, profile, model) in Stages)
                {
                    var shader = shaders.Element(ns + element);
                    if (shader is null) continue;
                    string id = $"{className}.{stage}";
                    if (!names.Add(id)) throw new InvalidDataException($"Duplicate Metal shader: {id}.");
                    string entry = RequiredAttribute(shader, "EntryPoint", passPath);
                    string hlsl = ResolvePath(RequiredAttribute(shader, "Source", passPath));
                    string spirv = Path.Combine(output, id + ".spv");
                    Log.LogMessage(MessageImportance.High, "Compiling native Metal shader: {0} [{1}, {2}]", id, entry, hlsl);
                    if (!CompileToSpirv(hlsl, entry, profile, spirv)) return false;
                    intermediate.Add(new TaskItem(spirv));

                    using var compiler = new MetalSpirvCross(File.ReadAllBytes(spirv), entry, model);
                    var metadata = new XElement("MetalShader");
                    if (model == ExecutionModel.Vertex)
                    {
                        vertexOutputs = ReadInterface(compiler, ResourceType.StageOutput)
                            .ToDictionary(input => input.Semantic, input => input.Index);
                        foreach (var input in ReadInterface(compiler, ResourceType.StageInput))
                            metadata.Add(new XElement("VertexInput", new XAttribute("Semantic", input.Semantic), new XAttribute("Index", input.Index)));
                    }
                    else if (model == ExecutionModel.Fragment)
                    {
                        // DXC assigns locations per stage; an unused or reordered pixel input must
                        // not change its connection to a vertex output with the same HLSL semantic.
                        foreach (var input in ReadInterface(compiler, ResourceType.StageInput))
                        {
                            if (!vertexOutputs.TryGetValue(input.Semantic, out uint location))
                                throw new InvalidDataException($"{id}: no vertex output for pixel input {input.Semantic}.");
                            compiler.Set(input.Resource, Decoration.Location, location);
                        }
                    }
                    else
                    {
                        var (x, y, z) = compiler.GetThreadgroupSize();
                        if (x == 0 || y == 0 || z == 0)
                            throw new InvalidDataException($"{id}: missing compute threadgroup size.");

                        metadata.Add(new XElement("Threads", new XAttribute("X", x), new XAttribute("Y", y), new XAttribute("Z", z)));
                    }

                    metadata.Add(MapBindings(compiler, model));
                    var (msl, function) = compiler.Compile();
                    metadata.SetAttributeValue("EntryPoint", function);
                    AddResource(compiled, output, id + ".msl", msl);
                    AddResource(compiled, output, id + ".msl.xml", metadata.ToString());
                }
            }
            CompiledShaders = compiled.ToArray();
            IntermediateFiles = intermediate.ToArray();
            return true;
        }
        catch (Exception error) when (error is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            Log.LogError("Cannot use SPIRV-Cross at '{0}'. Set -p:MetalSpirvCrossLibrary=/path/to/libspirv-cross-c-shared.dylib from a macOS Vulkan SDK matching the build host. {1}",
                SpirvCrossLibrary, error.Message.Split('\n')[0]);
            return false;
        }
        catch (Exception error)
        {
            Log.LogErrorFromException(error, showStackTrace: true);
            return false;
        }
    }

    private static IEnumerable<(Resource Resource, string Semantic, uint Index)> ReadInterface(MetalSpirvCross compiler, ResourceType type)
    {
        // Built-ins such as SV_Position are not user varyings and have no Location.
        foreach (var item in compiler.Resources(type))
            yield return (item, compiler.Semantic(item), compiler.Get(item, Decoration.Location));
    }

    private static IEnumerable<XElement> MapBindings(MetalSpirvCross compiler, ExecutionModel model)
    {
        var next = new Dictionary<string, uint>();
        var seen = new HashSet<(uint Type, uint Slot)>();
        foreach (var (type, kind, limit) in ResourceTypes)
        {
            var resources = compiler.Resources(type)
                .Select(resource => (Resource: resource, Binding: compiler.Get(resource, Decoration.Binding)))
                .OrderBy(resource => resource.Binding);
            foreach (var (resource, binding) in resources)
            {
                if (compiler.Get(resource, Decoration.DescriptorSet) != 0)
                    throw new NotSupportedException($"{resource.Name}: Metal supports only HLSL register space0.");

                uint register = binding / RegisterRange;
                uint slot = binding % RegisterRange;
                string registerName = (type, register) switch
                {
                    (ResourceType.UniformBuffer, 0) => "CBV",
                    (ResourceType.SeparateImage or ResourceType.StorageBuffer, 1) => "SRV",
                    (ResourceType.StorageImage or ResourceType.StorageBuffer, 2) => "UAV",
                    (ResourceType.SeparateSampler, 3) => "SMP",
                    _ => throw new NotSupportedException($"{resource.Name}: unsupported HLSL register for {kind}.")
                };
                if (!seen.Add((register, slot))) throw new InvalidDataException($"Duplicate HLSL register {registerName}{slot}.");
                if (compiler.IsArray(resource)) throw new NotSupportedException($"{resource.Name}: Metal does not support descriptor arrays.");
                next.TryGetValue(kind, out uint index);
                if (model == ExecutionModel.Vertex && kind == "buffer" && index == MetalShaderAbi.VertexBufferSlot) index++;
                if (index >= limit) throw new NotSupportedException($"Too many Metal {kind} bindings.");
                next[kind] = index + 1;
                compiler.Set(resource, Decoration.Binding, index);
                yield return new XElement("Binding", new XAttribute("Type", registerName), new XAttribute("Slot", slot),
                    new XAttribute("Kind", kind), new XAttribute("Index", index));
            }
        }
    }

    private bool CompileToSpirv(string source, string entry, string profile, string output)
    {
        var arguments = new CommandLineBuilder();
        arguments.AppendFileNameIfNotNull(source);
        arguments.AppendSwitchIfNotNull("-E ", entry);
        arguments.AppendSwitchIfNotNull("-T ", profile + "_" + ShaderModel);
        arguments.AppendSwitchIfNotNull("-Fo ", output);
        arguments.AppendSwitch("-spirv -fvk-use-dx-layout -fspv-reflect");
        arguments.AppendSwitch(FormattableString.Invariant($"-fvk-t-shift {RegisterRange} 0 -fvk-u-shift {2 * RegisterRange} 0 -fvk-s-shift {3 * RegisterRange} 0"));
        foreach (var directory in IncludeDirectories)
            arguments.AppendSwitchIfNotNull("-I ", ResolvePath(directory.ItemSpec));

        File.Delete(output); // Never reuse a stale SPIR-V module if DXC fails to write a new one.
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = DxcPath.Contains("/") || DxcPath.Contains("\\") ? ResolvePath(DxcPath) : DxcPath,
            Arguments = arguments.ToString(),
            WorkingDirectory = ProjectDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        }) ?? throw new InvalidOperationException($"Cannot start DXC: {DxcPath}.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        string info = stdout.GetAwaiter().GetResult(), error = stderr.GetAwaiter().GetResult();
        if (!string.IsNullOrWhiteSpace(info)) Log.LogMessage(MessageImportance.High, "{0}", info);
        if (process.ExitCode != 0)
        {
            Log.LogError("DXC failed for '{0}' ({1}), exit code {2}:\n{3}", source, entry, process.ExitCode, error);
            return false;
        }
        if (!string.IsNullOrWhiteSpace(error)) Log.LogMessage(MessageImportance.High, "{0}", error);
        if (File.Exists(output) && new FileInfo(output).Length != 0) return true;
        Log.LogError("DXC did not produce a SPIR-V module for '{0}' ({1}).", source, entry);
        return false;
    }

    private string ResolvePath(string path) => PathHelper.ResolvePath(ProjectDirectory, path);

    private static string RequiredAttribute(XElement shader, string attribute, string path)
        => ((string?)shader.Attribute(attribute))?.Trim() is { Length: > 0 } value ? value
            : throw new InvalidDataException($"{path}: {shader.Name.LocalName} is missing {attribute}.");

    private static void AddResource(List<ITaskItem> compiled, string directory, string name, string contents)
    {
        string path = Path.Combine(directory, name);
        // Unchanged embedded resources should not invalidate the project's C# compilation.
        if (!File.Exists(path) || !string.Equals(File.ReadAllText(path), contents, StringComparison.Ordinal))
            File.WriteAllText(path, contents);

        var item = new TaskItem(path);
        item.SetMetadata("LogicalName", name);
        item.SetMetadata("WithCulture", "false");
        compiled.Add(item);
    }
}
