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

                var textureResourceIds = ReadTextureResourceIds(document);

                // spirv-cross combines each texture/sampler pair into one GLSL sampler
                // uniform, so the build step is the only place that knows the pairings.
                var combinedSamplerUnits = new Dictionary<(string Texture, string Sampler), int>();
                var combinedSamplers = new SortedDictionary<int, (string Texture, string Sampler)>();

                foreach (var shader in ReadShaders(document, textureResourceIds))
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
    }

    private static IEnumerable<ShaderSource> ReadShaders(XDocument document, HashSet<string> textureResourceIds)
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
                    }
                }
            }

            yield return shaderSource;
        }
    }

    private static HashSet<string> ReadTextureResourceIds(XDocument document)
    {
        var resourceIds = new HashSet<string>(StringComparer.Ordinal);
        var root = document.Root!;
        var ns = root.Name.Namespace;

        if (root.Element(ns + "RenderPass.Parameters") is { } parameters)
        {
            foreach (var element in parameters.Elements())
            {
                if (element.Name.LocalName is not ("Texture2D" or "Texture2DArray")) continue;

                string? name = element.Attribute("Name")?.Value.Trim();
                if (name is { Length: > 0 }) resourceIds.Add(name);
            }
        }

        if (root.Element(ns + "RenderPass.Resources") is { } resources)
        {
            foreach (var element in resources.Elements())
            {
                if (element.Name.LocalName is not ("Texture2D" or "Texture2DArray")) continue;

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
