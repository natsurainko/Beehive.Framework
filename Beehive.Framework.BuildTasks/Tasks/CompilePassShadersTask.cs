using System.Diagnostics;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Nrk.SourceGenerator.Common.Extensions;
using Task = Microsoft.Build.Utilities.Task;

namespace Beehive.Framework.BuildTasks.Tasks;

public sealed class CompilePassShadersTask : Task
{
    [Required]
    public ITaskItem[] Sources { get; set; } = Array.Empty<ITaskItem>();

    [Required]
    public string ProjectDirectory { get; set; } = "";

    [Required]
    public string OutputDirectory { get; set; } = "";

    [Required]
    public string DxcPath { get; set; } = "";

    public ITaskItem[] IncludeDirectories { get; set; } = Array.Empty<ITaskItem>();

    public string ShaderModel { get; set; } = "6_0";

    [Output]
    public ITaskItem[] CompiledShaders { get; set; } = Array.Empty<ITaskItem>();

    public override bool Execute()
    {
        CompiledShaders = Array.Empty<ITaskItem>();

        try
        {
            var outputDirectory = ResolveProjectPath(OutputDirectory);
            Directory.CreateDirectory(outputDirectory);

            var compiledShaders = new List<ITaskItem>();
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

                foreach (var shader in ReadShaders(document))
                {
                    // Shared naming convention for the build task and generated accessors:
                    // {XML Class}.{Stage}.dxil
                    var name = $"{passClass}.{shader.Stage}";
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.Contains("/") || name.Contains("\\"))
                        throw new InvalidOperationException($"Invalid shader name: {name}");

                    if (!names.Add(name))
                        throw new InvalidOperationException($"Duplicate shader name: {name}");

                    var shaderPath = ResolveProjectPath(shader.Source);
                    var outputPath = Path.Combine(outputDirectory, name + ".dxil");
                    var profile = GetProfile(shader.Stage);

                    // Never treat an old output as the result of this compilation.
                    File.Delete(outputPath);

                    Log.LogMessage(
                        MessageImportance.High,
                        "Compiling shader: {0} [EntryPoint={1}, Profile={2}]",
                        shaderPath, shader.EntryPoint, profile);
                    
                    if (!CompileShader(shaderPath, shader.EntryPoint, profile, outputPath))
                    {
                        File.Delete(outputPath);
                        return false;
                    }

                    Log.LogMessage(
                        MessageImportance.High,
                        "Shader compiled: {0}",
                        outputPath);
                    
                    var item = new TaskItem(outputPath);
                    item.SetMetadata("LogicalName", name + ".dxil");
                    item.SetMetadata("WithCulture", "false");
                    compiledShaders.Add(item);
                }
            }

            CompiledShaders = compiledShaders.ToArray();
            return !Log.HasLoggedErrors;
        }
        catch (Exception exception)
        {
            Log.LogErrorFromException(exception, showStackTrace: true);
            return false;
        }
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
    }

    private static IEnumerable<ShaderSource> ReadShaders(XDocument document)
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

            yield return new ShaderSource
            {
                Stage = stage,
                Source = element.Attribute("Source")?.Value.Trim()
                         ?? throw new InvalidOperationException($"Missing shader Source: {element.Name}"),
                EntryPoint = element.Attribute("EntryPoint")?.Value.Trim()
                             ?? throw new InvalidOperationException($"Missing shader EntryPoint: {element.Name}")
            };
        }
    }

    private string GetProfile(ShaderStage stage) => stage switch
    {
        ShaderStage.Vertex => "vs_" + ShaderModel,
        ShaderStage.Pixel => "ps_" + ShaderModel,
        ShaderStage.Compute => "cs_" + ShaderModel,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    private string ResolveProjectPath(string path) => Path.GetFullPath(Path.Combine(
        ProjectDirectory,
        path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));

    private bool CompileShader(string sourcePath, string entryPoint, string profile, string outputPath)
    {
        var arguments = new CommandLineBuilder();
        arguments.AppendFileNameIfNotNull(sourcePath);
        arguments.AppendSwitchIfNotNull("-E ", entryPoint);
        arguments.AppendSwitchIfNotNull("-T ", profile);
        arguments.AppendSwitchIfNotNull("-Fo ", outputPath);

        foreach (var directory in IncludeDirectories)
            arguments.AppendSwitchIfNotNull("-I ", ResolveProjectPath(directory.ItemSpec));

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = DxcPath.Contains("/") || DxcPath.Contains("\\")
                    ? ResolveProjectPath(DxcPath)
                    : DxcPath,
                Arguments = arguments.ToString(),
                WorkingDirectory = ProjectDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        if (!process.Start())
            throw new InvalidOperationException($"Cannot start DXC: {DxcPath}");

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
            Log.LogError("DXC failed for '{0}' ({1}, {2}), exit code {3}.\n{4}",
                sourcePath, entryPoint, profile, process.ExitCode, error);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(error))
            Log.LogMessage(MessageImportance.High, "{0}", error);

        if (!File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
        {
            Log.LogError("DXC did not produce a non-empty output: {0}", outputPath);
            return false;
        }

        return true;
    }
}
