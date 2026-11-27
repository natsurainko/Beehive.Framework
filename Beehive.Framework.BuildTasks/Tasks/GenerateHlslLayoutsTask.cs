using Beehive.Framework.BuildTasks.Emitters;
using Microsoft.Build.Framework;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.BuildTasks.Tasks;

public sealed class GenerateHlslLayoutsTask : Microsoft.Build.Utilities.Task
{
    [Required]
    public ITaskItem[] Sources { get; set; } = Array.Empty<ITaskItem>();

    [Required]
    public ITaskItem[] References { get; set; } = Array.Empty<ITaskItem>();

    [Required]
    public string OutputDirectory { get; set; } = "";

    public string DefineConstants { get; set; } = "";

    public override bool Execute()
    {
        try
        {
            var options = new CSharpParseOptions(LanguageVersion.Latest,
                preprocessorSymbols: DefineConstants.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries));

            var trees = Sources.Select(item =>
            {
                var path = item.GetMetadata("FullPath");
                return CSharpSyntaxTree.ParseText(File.ReadAllText(path), options, path);
            });

            var references = References.Select(item =>
                MetadataReference.CreateFromFile(item.GetMetadata("FullPath")));
            var compilation = CSharpCompilation.Create(
                "GenerateHlslLayoutsAnalysis",
                trees,
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            Directory.CreateDirectory(OutputDirectory);
            
            File.WriteAllText(
                Path.Combine(OutputDirectory, "BufferLayouts.hlsli"),
                HlslBufferLayoutEmitter.Emit(compilation)
            );
            File.WriteAllText(
                Path.Combine(OutputDirectory, "InputLayouts.hlsli"),
                HlslInputLayoutEmitter.Emit(compilation)
            );

            return true;
        }
        catch (Exception exception)
        {
            Log.LogErrorFromException(exception, showStackTrace: true);
            return false;
        }
    }
}
