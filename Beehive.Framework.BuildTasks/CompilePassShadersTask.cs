using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Beehive.Framework.SourceGenerator.Shared.Helpers;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.CodeAnalysis.Text;

namespace Beehive.Framework.BuildTasks;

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

    public string ResourcePrefix { get; set; } = "Beehive.Shaders.";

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
                var text = SourceText.From(File.ReadAllText(passPath));
                var (document, exception) = XmlHelper.TryParse(text.ToString());
                XmlFile xmlFile = (passPath, text, document, exception);

                if (xmlFile.Exception is not null)
                {
                    Log.LogError(null, null, null, passPath,
                        xmlFile.Exception.LineNumber, xmlFile.Exception.LinePosition, 0, 0,
                        "{0}", xmlFile.Exception.Message);
                    return false;
                }

                var root = xmlFile.Document?.Root
                    ?? throw new InvalidOperationException($"Missing XML root: {passPath}");

                if (root.Name.LocalName != "RenderPass")
                    throw new InvalidOperationException($"Expected RenderPass root: {passPath}");

                var passClass = root.MustAttribute("Class");

                foreach (var shader in ReadShaders(xmlFile))
                {
                    // Shared naming convention for the build task and generated accessors:
                    // {ResourcePrefix}{XML Class}.{RenderShaderType}.dxil
                    var name = $"{passClass}.{shader.Type}";
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.Contains("/") || name.Contains("\\"))
                        throw new InvalidOperationException($"Invalid shader name: {name}");

                    if (!names.Add(name))
                        throw new InvalidOperationException($"Duplicate shader name: {name}");

                    var shaderPath = ResolveProjectPath(shader.Source);
                    var outputPath = Path.Combine(outputDirectory, name + ".dxil");
                    var profile = GetProfile(shader.Type);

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
                    item.SetMetadata("LogicalName", ResourcePrefix + name + ".dxil");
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

    private static IEnumerable<RenderShaderModel> ReadShaders(XmlFile xmlFile)
    {
        var root = xmlFile.Document!.Root!;
        var ns = root.Name.Namespace;
        var shaders = root.Element(ns + "RenderPass.Shaders");
        if (shaders is null) yield break;

        foreach (var element in shaders.Elements())
        {
            if (element.Name.Namespace != ns)
                throw new InvalidOperationException($"Unexpected shader namespace: {element.Name}");

            yield return RenderShaderModel.TryParse(xmlFile, element)
                ?? throw new InvalidOperationException($"Unknown shader element: {element.Name}");
        }
    }

    private string GetProfile(RenderShaderType type) => type switch
    {
        RenderShaderType.Vertex => "vs_" + ShaderModel,
        RenderShaderType.Pixel => "ps_" + ShaderModel,
        RenderShaderType.Compute => "cs_" + ShaderModel,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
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
