using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Nrk.SourceGenerator.Common.Extensions;
using Task = Microsoft.Build.Utilities.Task;

namespace Beehive.Framework.BuildTasks.Tasks;

/// <summary>
/// Compiles pass HLSL to GLSL for the OpenGL backend: DXC produces SPIR-V with GL layout,
/// spirv-val validates it for OpenGL 4.5, and spirv-cross emits GLSL for OpenGL 4.6.
/// </summary>
public sealed class CompileOpenGLPassShadersTask : Task
{
    private const string CombinedSamplerPrefix = "SPIRV_Cross_Combined";
    private const string DummySamplerName = "SPIRV_Cross_DummySampler";

    private static readonly Regex CombinedSamplerRegex = new(
        @"layout\s*\(\s*binding\s*=\s*\d+\s*\)\s*uniform\s+(?<type>sampler\w*)\s+(?<name>" +
        CombinedSamplerPrefix + @"\w+)\s*;",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex StorageBufferRegex = new(
        @"layout\s*\((?<layout>[^)]*)\)\s*(?<qualifier>readonly\s+)?buffer\s+\w+\s*\{[^}]*\}\s*(?<instance>\w+)\s*;",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static readonly Regex ImageRegex = new(
        @"layout\s*\((?<layout>[^)]*)\)\s*uniform\s+" +
        @"(?<qualifiers>(?:(?:coherent|volatile|restrict|readonly|writeonly)\s+)*)" +
        @"(?<type>image[A-Za-z0-9]*)\s+(?<name>\w+)\s*;",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ImageFormatRegex = new(
        @"\b(?:rgba|rg|r)(?:8|16|32)(?:f|i|ui)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [Required]
    public ITaskItem[] Sources { get; set; } = Array.Empty<ITaskItem>();

    [Required]
    public string ProjectDirectory { get; set; } = "";

    [Required]
    public string OutputDirectory { get; set; } = "";

    [Required]
    public string DxcPath { get; set; } = "";

    [Required]
    public string SpirvValPath { get; set; } = "";

    [Required]
    public string SpirvCrossPath { get; set; } = "";

    public ITaskItem[] IncludeDirectories { get; set; } = Array.Empty<ITaskItem>();

    public string ShaderModel { get; set; } = "6_0";

    public string GlslVersion { get; set; } = "460";

    public bool FlipVertY { get; set; } = true;

    [Output]
    public ITaskItem[] CompiledShaders { get; set; } = Array.Empty<ITaskItem>();

    /// <summary>
    /// Texture unit assignments for combined texture/sampler pairs, consumed by the
    /// OpenGL source generator to emit the matching bind calls.
    /// </summary>
    [Output]
    public ITaskItem[] CompiledBindingMaps { get; set; } = Array.Empty<ITaskItem>();

    public override bool Execute()
    {
        CompiledShaders = Array.Empty<ITaskItem>();
        CompiledBindingMaps = Array.Empty<ITaskItem>();

        try
        {
            var outputDirectory = ResolveProjectPath(OutputDirectory);
            Directory.CreateDirectory(outputDirectory);

            var compiledShaders = new List<ITaskItem>();
            var compiledBindingMaps = new List<ITaskItem>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var source in Sources)
            {
                var passPath = ResolveProjectPath(source.ItemSpec);

                XDocument document;
                try
                {
                    document = XDocument.Parse(File.ReadAllText(passPath), LoadOptions.SetLineInfo);
                }
                catch (XmlException exception)
                {
                    Log.LogError(null, null, null, passPath,
                        exception.LineNumber, exception.LinePosition, 0, 0,
                        "{0}", exception.Message);
                    return false;
                }

                var root = document.Root
                    ?? throw new InvalidOperationException($"Missing XML root: {passPath}");

                if (root.Name.LocalName != "RenderPass")
                    throw new InvalidOperationException($"Expected RenderPass root: {passPath}");

                var passClass = root.Attribute("Class")?.Value.Trim().TrimGlobalPrefix()
                    ?? throw new InvalidOperationException($"Missing RenderPass Class: {passPath}");

                var textureFormats = ReadTextureFormats(document);
                var textureResourceIds = new HashSet<string>(textureFormats.Keys, StringComparer.Ordinal);
                var structuredBufferResourceIds = ReadResourceIds(document, "StructuredBuffer");
                var rwStructuredBufferResourceIds = ReadResourceIds(document, "RWStructuredBuffer");

                // spirv-cross combines each texture/sampler pair into one GLSL sampler
                // uniform, so the build step is the only place that knows the pairings.
                var combinedSamplerUnits = new Dictionary<(string Texture, string Sampler), int>();
                var combinedSamplers = new SortedDictionary<int, (string Texture, string Sampler)>();

                // Storage buffers at t# and u# registers can collide in OpenGL binding
                // points; every buffer gets its own binding point instead.
                var storageBufferUnits = new Dictionary<string, int>();
                var storageBuffers = new SortedDictionary<int, string>();

                // Image units are a separate namespace from texture and storage-buffer
                // bindings, but different shader stages can declare different resources
                // at the same u# register, so every image gets its own unit per pass.
                var imageUnits = new Dictionary<(string Resource, string Access), int>();
                var images = new SortedDictionary<int, (string Resource, string Access)>();

                foreach (var shader in ReadShaders(
                             document,
                             textureResourceIds,
                             structuredBufferResourceIds,
                             rwStructuredBufferResourceIds))
                {
                    // Shared naming convention for the build task and generated accessors:
                    // {XML Class}.{Stage}.glsl
                    var name = $"{passClass}.{shader.Stage}";
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.Contains("/") || name.Contains("\\"))
                        throw new InvalidOperationException($"Invalid shader name: {name}");

                    if (!names.Add(name))
                        throw new InvalidOperationException($"Duplicate shader name: {name}");

                    var shaderPath = ResolveProjectPath(shader.Source);
                    var spirvPath = Path.Combine(outputDirectory, name + ".spv");
                    var glslPath = Path.Combine(outputDirectory, name + ".glsl");
                    var profile = GetProfile(shader.Stage);

                    // Never treat an old output as the result of this compilation.
                    File.Delete(spirvPath);
                    File.Delete(glslPath);

                    Log.LogMessage(
                        MessageImportance.High,
                        "Compiling OpenGL shader: {0} [EntryPoint={1}, Profile={2}]",
                        shaderPath, shader.EntryPoint, profile);

                    if (!CompileToSpirv(shaderPath, shader.EntryPoint, profile, spirvPath))
                        return false;

                    if (!ValidateSpirv(spirvPath, name))
                        return false;

                    if (!CrossCompileToGlsl(spirvPath, glslPath, shader.Stage, name))
                        return false;

                    if (!RewriteCombinedSamplers(
                            glslPath, shader, combinedSamplerUnits, combinedSamplers))
                        return false;

                    if (!RewriteStorageBuffers(
                            glslPath, shader, storageBufferUnits, storageBuffers))
                        return false;

                    if (!RewriteImages(
                            glslPath, shader, textureFormats, imageUnits, images))
                        return false;

                    var item = new TaskItem(glslPath);
                    item.SetMetadata("LogicalName", name + ".glsl");
                    item.SetMetadata("WithCulture", "false");
                    compiledShaders.Add(item);

                    Log.LogMessage(
                        MessageImportance.High,
                        "Shader compiled: {0}",
                        glslPath);
                }

                var bindingMapPath = Path.Combine(outputDirectory, passClass + ".glbindings");
                File.Delete(bindingMapPath);

                var bindingMap = new StringBuilder();
                bindingMap.Append("pass|").AppendLine(passClass);
                foreach (var pair in combinedSamplers)
                    bindingMap.Append(pair.Key).Append('|').Append(pair.Value.Texture).Append('|').AppendLine(pair.Value.Sampler);
                foreach (var pair in storageBuffers)
                    bindingMap.Append("buffer|").Append(pair.Key).Append('|').AppendLine(pair.Value);
                foreach (var pair in images)
                    bindingMap.Append("image|").Append(pair.Key).Append('|')
                        .Append(pair.Value.Resource).Append('|').AppendLine(pair.Value.Access);
                File.WriteAllText(bindingMapPath, bindingMap.ToString());

                compiledBindingMaps.Add(new TaskItem(bindingMapPath));
            }

            CompiledShaders = compiledShaders.ToArray();
            CompiledBindingMaps = compiledBindingMaps.ToArray();
            return !Log.HasLoggedErrors;
        }
        catch (Exception exception)
        {
            Log.LogErrorFromException(exception, showStackTrace: true);
            return false;
        }
    }

    private bool CompileToSpirv(string sourcePath, string entryPoint, string profile, string outputPath)
    {
        var arguments = new CommandLineBuilder();
        arguments.AppendFileNameIfNotNull(sourcePath);
        arguments.AppendSwitchIfNotNull("-E ", entryPoint);
        arguments.AppendSwitchIfNotNull("-T ", profile);
        arguments.AppendSwitch("-spirv");
        arguments.AppendSwitch("-fvk-use-gl-layout");
        arguments.AppendSwitchIfNotNull("-Fo ", outputPath);

        foreach (var directory in IncludeDirectories)
            arguments.AppendSwitchIfNotNull("-I ", ResolveProjectPath(directory.ItemSpec));

        if (!RunTool(DxcPath, arguments.ToString(), "DXC", sourcePath))
            return false;

        if (!File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
        {
            Log.LogError("DXC did not produce a non-empty SPIR-V output: {0}", outputPath);
            return false;
        }

        return true;
    }

    private bool ValidateSpirv(string spirvPath, string shaderName)
    {
        var arguments = new CommandLineBuilder();
        arguments.AppendSwitch("--target-env opengl4.5");
        arguments.AppendFileNameIfNotNull(spirvPath);

        return RunTool(SpirvValPath, arguments.ToString(), "spirv-val", shaderName);
    }

    private bool CrossCompileToGlsl(string spirvPath, string glslPath, ShaderStage stage, string shaderName)
    {
        var arguments = new CommandLineBuilder();
        arguments.AppendFileNameIfNotNull(spirvPath);
        arguments.AppendSwitchIfNotNull("--version ", GlslVersion);
        arguments.AppendSwitch("--combined-samplers-inherit-bindings");

        if (FlipVertY && stage == ShaderStage.Vertex)
            arguments.AppendSwitch("--flip-vert-y");

        arguments.AppendSwitchIfNotNull("--output ", glslPath);

        if (!RunTool(SpirvCrossPath, arguments.ToString(), "spirv-cross", shaderName))
            return false;

        if (!File.Exists(glslPath) || new FileInfo(glslPath).Length == 0)
        {
            Log.LogError("spirv-cross did not produce a non-empty GLSL output: {0}", glslPath);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Rewrites the bindings of the combined sampler uniforms emitted by spirv-cross.
    /// Every texture/sampler pair gets a unique texture unit so a texture sampled with
    /// multiple samplers does not alias the same unit, and records the pairings for
    /// the OpenGL source generator.
    /// </summary>
    private bool RewriteCombinedSamplers(
        string glslPath,
        ShaderSource shader,
        Dictionary<(string Texture, string Sampler), int> units,
        SortedDictionary<int, (string Texture, string Sampler)> combinedSamplers)
    {
        string text = File.ReadAllText(glslPath);
        var success = true;

        string rewritten = CombinedSamplerRegex.Replace(text, match =>
        {
            string type = match.Groups["type"].Value;
            string name = match.Groups["name"].Value;

            if (!TryResolveCombinedSampler(name, shader, out string texture, out string sampler, out string? error))
            {
                Log.LogError("OpenGL shader '{0}': {1}", shader.Source, error);
                success = false;
                return match.Value;
            }

            if (!units.TryGetValue((texture, sampler), out int unit))
            {
                unit = combinedSamplers.Count; // texture units are assigned sequentially
                units.Add((texture, sampler), unit);
                combinedSamplers.Add(unit, (texture, sampler));
            }

            return $"layout(binding = {unit}) uniform {type} {name};";
        });

        if (!success) return false;

        File.WriteAllText(glslPath, rewritten);
        return true;
    }

    private static bool TryResolveCombinedSampler(
        string variableName,
        ShaderSource shader,
        out string textureResource,
        out string samplerResource,
        out string? error)
    {
        textureResource = "";
        samplerResource = "";
        error = null;

        // spirv-cross names combined samplers SPIRV_Cross_Combined<texture><sampler>,
        // and adds a dummy sampler suffix when a texture is only used with texel fetches.
        string suffix = variableName.Substring(CombinedSamplerPrefix.Length);
        var matches = new List<(string Texture, string Sampler)>();

        foreach (var texture in shader.TextureBindings)
        {
            foreach (var sampler in shader.SamplerBindings)
            {
                if (string.Equals(suffix, texture.Name + sampler.Name, StringComparison.Ordinal))
                    matches.Add((texture.Resource, sampler.Resource));
            }

            if (string.Equals(suffix, texture.Name + DummySamplerName, StringComparison.Ordinal))
                matches.Add((texture.Resource, ""));
        }

        if (matches.Count == 0)
        {
            error = $"Cannot resolve combined sampler '{variableName}'. " +
                    "Ensure the sampler and texture bindings are declared by the pass shader.";
            return false;
        }

        if (matches.Count > 1)
        {
            error = $"Combined sampler '{variableName}' is ambiguous between multiple texture/sampler pairs. " +
                    "Rename the HLSL variables so their concatenated names stay unique.";
            return false;
        }

        (textureResource, samplerResource) = matches[0];
        return true;
    }

    /// <summary>
    /// Assigns every storage buffer its own OpenGL binding point. Structured buffers
    /// read through t# registers and read-write buffers through u# registers can share
    /// the same register number, which would alias the same binding point in OpenGL.
    /// </summary>
    private bool RewriteStorageBuffers(
        string glslPath,
        ShaderSource shader,
        Dictionary<string, int> units,
        SortedDictionary<int, string> storageBuffers)
    {
        string text = File.ReadAllText(glslPath);
        var success = true;

        string rewritten = StorageBufferRegex.Replace(text, match =>
        {
            string instance = match.Groups["instance"].Value;
            string? resource = null;

            foreach (var binding in shader.BufferBindings)
            {
                // spirv-cross prefixes GLSL reserved words with an underscore
                // (for example 'output' becomes '_output').
                if (string.Equals(binding.Name, instance, StringComparison.Ordinal) ||
                    string.Equals("_" + binding.Name, instance, StringComparison.Ordinal) ||
                    string.Equals(binding.Name, "_" + instance, StringComparison.Ordinal))
                {
                    resource = binding.Resource;
                    break;
                }
            }

            if (resource is null or { Length: 0 })
            {
                Log.LogError(
                    "OpenGL shader '{0}': cannot resolve storage buffer '{1}'. " +
                    "Ensure the buffer binding is declared by the pass shader.",
                    shader.Source, instance);
                success = false;
                return match.Value;
            }

            if (!units.TryGetValue(resource, out int unit))
            {
                unit = storageBuffers.Count;
                units.Add(resource, unit);
                storageBuffers.Add(unit, resource);
            }

            string declaration = match.Value;
            if (Regex.IsMatch(match.Groups["layout"].Value, @"binding\s*=\s*\d+"))
            {
                declaration = Regex.Replace(declaration, @"binding\s*=\s*\d+", $"binding = {unit}");
            }
            else
            {
                string layout = match.Groups["layout"].Value.Trim();
                string newLayout = layout.Length == 0
                    ? $"binding = {unit}"
                    : $"binding = {unit}, {layout}";

                declaration = declaration.Replace(match.Groups["layout"].Value, newLayout);
            }

            return declaration;
        });

        if (!success) return false;

        File.WriteAllText(glslPath, rewritten);
        return true;
    }

    /// <summary>
    /// Assigns every unordered-access texture its own OpenGL image unit (image units
    /// are shared by all stages of a pass) and rewrites the GLSL image declarations.
    /// When the pass declares a texture format, the image format qualifier is aligned
    /// with it so OpenGL can bind the resource's internal format.
    /// </summary>
    private bool RewriteImages(
        string glslPath,
        ShaderSource shader,
        Dictionary<string, string?> textureFormats,
        Dictionary<(string Resource, string Access), int> units,
        SortedDictionary<int, (string Resource, string Access)> images)
    {
        string text = File.ReadAllText(glslPath);
        var success = true;

        string rewritten = ImageRegex.Replace(text, match =>
        {
            string type = match.Groups["type"].Value;
            string name = match.Groups["name"].Value;

            if (type is not ("image2D" or "image2DArray"))
            {
                Log.LogError(
                    "OpenGL shader '{0}': image type '{1}' is not supported. Only 2D and 2D-array unordered-access textures can be used.",
                    shader.Source, type);
                success = false;
                return match.Value;
            }

            if (!TryResolveImageBinding(name, shader, out ImageBindingSource binding, out string? error))
            {
                Log.LogError("OpenGL shader '{0}': {1}", shader.Source, error);
                success = false;
                return match.Value;
            }

            var key = (binding.Resource, binding.Access);
            if (!units.TryGetValue(key, out int unit))
            {
                unit = images.Count; // image units are assigned sequentially
                units.Add(key, unit);
                images.Add(unit, key);
            }

            string? format = null;
            if (textureFormats.TryGetValue(binding.Resource, out string? declaredFormat) &&
                declaredFormat is { Length: > 0 })
            {
                format = GetGlslImageFormat(declaredFormat);
                if (format is null)
                {
                    Log.LogError(
                        "OpenGL shader '{0}': texture '{1}' with format '{2}' cannot be bound as an unordered-access image.",
                        shader.Source, binding.Resource, declaredFormat);
                    success = false;
                    return match.Value;
                }
            }

            string layout = match.Groups["layout"].Value;
            string newLayout = RewriteImageLayout(layout, unit, format);

            return match.Value.Replace(layout, newLayout);
        });

        if (!success) return false;

        File.WriteAllText(glslPath, rewritten);
        return true;
    }

    private static bool TryResolveImageBinding(
        string variableName,
        ShaderSource shader,
        out ImageBindingSource binding,
        out string? error)
    {
        binding = null!;
        error = null;
        var matches = new List<ImageBindingSource>();

        foreach (ImageBindingSource candidate in shader.ImageBindings)
        {
            // spirv-cross prefixes GLSL reserved words with an underscore.
            if (string.Equals(candidate.Name, variableName, StringComparison.Ordinal) ||
                string.Equals("_" + candidate.Name, variableName, StringComparison.Ordinal) ||
                string.Equals(candidate.Name, "_" + variableName, StringComparison.Ordinal))
            {
                matches.Add(candidate);
            }
        }

        if (matches.Count == 0)
        {
            error = $"Cannot resolve unordered-access texture '{variableName}'. " +
                    "Ensure the image binding is declared by the pass shader.";
            return false;
        }

        if (matches.Count > 1)
        {
            error = $"Unordered-access texture '{variableName}' is ambiguous between multiple bindings. " +
                    "Rename the HLSL variables so their names stay unique.";
            return false;
        }

        binding = matches[0];
        return true;
    }

    private static string RewriteImageLayout(string layout, int unit, string? format)
    {
        string result = Regex.IsMatch(layout, @"binding\s*=\s*\d+")
            ? Regex.Replace(layout, @"binding\s*=\s*\d+", $"binding = {unit}")
            : $"binding = {unit}, {layout}";

        if (format is not null)
        {
            result = ImageFormatRegex.IsMatch(result)
                ? ImageFormatRegex.Replace(result, format)
                : $"{result}, {format}";
        }

        return result;
    }

    /// <summary>
    /// Maps the schema texture format to the GLSL image format qualifier used by the
    /// shader. Returns <see langword="null"/> for formats that cannot back an image.
    /// </summary>
    private static string? GetGlslImageFormat(string format) => format switch
    {
        "R8G8B8A8_UNorm" => "rgba8",
        "R16G16B16A16_Float" => "rgba16f",
        "R32G32B32A32_Float" => "rgba32f",
        "R8_UNorm" => "r8",
        "R16_Float" => "r16f",
        "R32_Float" => "r32f",
        _ => null
    };

    private bool RunTool(string toolPath, string arguments, string toolName, string input)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ResolveToolPath(toolPath),
                Arguments = arguments,
                WorkingDirectory = ProjectDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        if (!process.Start())
            throw new InvalidOperationException($"Cannot start {toolName}: {toolPath}");

        // Read both pipes concurrently to avoid a full-pipe deadlock.
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        var output = stdout.GetAwaiter().GetResult();
        var error = stderr.GetAwaiter().GetResult();

        if (!string.IsNullOrWhiteSpace(output))
            Log.LogMessage(MessageImportance.High, "{0}", output);

        if (process.ExitCode != 0)
        {
            Log.LogError("{0} failed for '{1}', exit code {2}.\n{3}",
                toolName, input, process.ExitCode, error);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(error))
            Log.LogMessage(MessageImportance.High, "{0}", error);

        return true;
    }

    private enum ShaderStage
    {
        Vertex,
        Pixel,
        Compute
    }

    private sealed class ShaderSource
    {
        public ShaderStage Stage { get; set; }

        public string Source { get; set; } = "";

        public string EntryPoint { get; set; } = "";

        public List<(string Name, string Resource)> TextureBindings { get; } = [];

        public List<(string Name, string Resource)> SamplerBindings { get; } = [];

        public List<(string Name, string Resource)> BufferBindings { get; } = [];

        public List<ImageBindingSource> ImageBindings { get; } = [];
    }

    private sealed class ImageBindingSource
    {
        public string Name { get; set; } = "";

        public string Resource { get; set; } = "";

        public string Access { get; set; } = "ReadWrite";
    }

    private static IEnumerable<ShaderSource> ReadShaders(
        XDocument document,
        HashSet<string> textureResourceIds,
        HashSet<string> structuredBufferResourceIds,
        HashSet<string> rwStructuredBufferResourceIds)
    {
        var root = document.Root!;
        var ns = root.Name.Namespace;
        var shaders = root.Element(ns + "RenderPass.Shaders");
        if (shaders is null) yield break;

        foreach (var element in shaders.Elements())
        {
            if (element.Name.Namespace != ns)
                throw new InvalidOperationException($"Unexpected shader namespace: {element.Name}");

            ShaderStage stage = element.Name.LocalName switch
            {
                "VertexShader" => ShaderStage.Vertex,
                "PixelShader" => ShaderStage.Pixel,
                "ComputeShader" => ShaderStage.Compute,
                _ => throw new InvalidOperationException($"Unknown shader element: {element.Name}")
            };

            var shaderSource = new ShaderSource
            {
                Stage = stage,
                Source = element.Attribute("Source")?.Value.Trim()
                         ?? throw new InvalidOperationException($"Missing shader Source: {element.Name}"),
                EntryPoint = element.Attribute("EntryPoint")?.Value.Trim()
                             ?? throw new InvalidOperationException($"Missing shader EntryPoint: {element.Name}")
            };

            var bindings = element.Element(ns + element.Name.LocalName + ".Bindings");
            if (bindings is not null)
            {
                foreach (var binding in bindings.Elements())
                {
                    string name = binding.Attribute("Name")?.Value.Trim() ?? "";
                    string resource = binding.Attribute("Resource")?.Value.Trim() ?? "";
                    if (name.Length == 0 || resource.Length == 0) continue;

                    switch (binding.Name.LocalName)
                    {
                        case "SamplerBinding":
                            shaderSource.SamplerBindings.Add((name, resource));
                            break;

                        case "ShaderResourceBinding" when textureResourceIds.Contains(resource):
                            shaderSource.TextureBindings.Add((name, resource));
                            break;

                        case "ShaderResourceBinding" when structuredBufferResourceIds.Contains(resource):
                            shaderSource.BufferBindings.Add((name, resource));
                            break;

                        case "UnorderedAccessBinding" when rwStructuredBufferResourceIds.Contains(resource):
                            shaderSource.BufferBindings.Add((name, resource));
                            break;

                        case "UnorderedAccessBinding" when textureResourceIds.Contains(resource):
                            shaderSource.ImageBindings.Add(new ImageBindingSource
                            {
                                Name = name,
                                Resource = resource,
                                Access = binding.Attribute("Access")?.Value.Trim() ?? "ReadWrite"
                            });
                            break;
                    }
                }
            }

            yield return shaderSource;
        }
    }

    /// <summary>
    /// Collects texture names and resource ids together with their declared format
    /// (parameters may omit it). The format lets the image rewrite align the GLSL
    /// image format qualifier with the texture's internal format.
    /// </summary>
    private static Dictionary<string, string?> ReadTextureFormats(XDocument document)
    {
        var textures = new Dictionary<string, string?>(StringComparer.Ordinal);
        var root = document.Root!;
        var ns = root.Name.Namespace;

        if (root.Element(ns + "RenderPass.Parameters") is { } parameters)
        {
            foreach (var element in parameters.Elements())
            {
                if (element.Name.LocalName is not ("Texture2D" or "Texture2DArray")) continue;

                string? name = element.Attribute("Name")?.Value.Trim();
                if (name is null or { Length: 0 }) continue;

                textures[name] = element.Attribute("Format")?.Value.Trim();
            }
        }

        if (root.Element(ns + "RenderPass.Resources") is { } resources)
        {
            foreach (var element in resources.Elements())
            {
                if (element.Name.LocalName is not ("Texture2D" or "Texture2DArray")) continue;

                string? id = element.Attribute("Id")?.Value.Trim();
                if (id is null or { Length: 0 }) continue;

                textures[id] = element.Attribute("Format")?.Value.Trim();
            }
        }

        return textures;
    }

    private static HashSet<string> ReadResourceIds(XDocument document, params string[] elementNames)
    {
        var resourceIds = new HashSet<string>(StringComparer.Ordinal);
        var root = document.Root!;
        var ns = root.Name.Namespace;

        if (root.Element(ns + "RenderPass.Parameters") is { } parameters)
        {
            foreach (var element in parameters.Elements())
            {
                if (!elementNames.Contains(element.Name.LocalName)) continue;

                string? name = element.Attribute("Name")?.Value.Trim();
                if (name is { Length: > 0 }) resourceIds.Add(name);
            }
        }

        if (root.Element(ns + "RenderPass.Resources") is { } resources)
        {
            foreach (var element in resources.Elements())
            {
                if (!elementNames.Contains(element.Name.LocalName)) continue;

                string? id = element.Attribute("Id")?.Value.Trim();
                if (id is { Length: > 0 }) resourceIds.Add(id);
            }
        }

        return resourceIds;
    }

    private string GetProfile(ShaderStage stage) => stage switch
    {
        ShaderStage.Vertex => "vs_" + ShaderModel,
        ShaderStage.Pixel => "ps_" + ShaderModel,
        ShaderStage.Compute => "cs_" + ShaderModel,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    private string ResolveToolPath(string path) =>
        path.Contains("/") || path.Contains("\\") ? ResolveProjectPath(path) : path;

    private string ResolveProjectPath(string path) => Path.GetFullPath(Path.Combine(
        ProjectDirectory,
        path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
}
