using System.Xml;
using System.Xml.Linq;
using Beehive.Framework.BuildTasks.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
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

    public string BindingsOutputDirectory { get; set; } = "";

    public ITaskItem[] PassDefinitions { get; set; } = Array.Empty<ITaskItem>();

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

            var bindingsDirectory = string.IsNullOrEmpty(BindingsOutputDirectory)
                ? Path.Combine(OutputDirectory, "Bindings")
                : BindingsOutputDirectory;
            Directory.CreateDirectory(bindingsDirectory);

            foreach (var passDefinition in PassDefinitions)
            {
                if (!GeneratePassBinding(passDefinition, bindingsDirectory)) 
                    return false;
            }

            return true;
        }
        catch (Exception exception)
        {
            Log.LogErrorFromException(exception, showStackTrace: true);
            return false;
        }
    }

    private bool GeneratePassBinding(ITaskItem passDefinition, string bindingsDirectory)
    {
        var path = passDefinition.GetMetadata("FullPath");
        if (string.IsNullOrEmpty(path))
            path = Path.GetFullPath(passDefinition.ItemSpec);

        XDocument document;
        try
        {
            document = XDocument.Parse(File.ReadAllText(path), LoadOptions.SetLineInfo);
        }
        catch (XmlException exception)
        {
            Log.LogError(null, null, null, path, exception.LineNumber, exception.LinePosition, 0, 0, "{0}", exception.Message);
            return false;
        }

        if (!SchemaParser.TryParse(document, out RenderPassModel? model) || model is null)
        {
            Log.LogError("Failed to parse pass definition: {0}", path);
            return false;
        }

        File.WriteAllText(
            Path.Combine(bindingsDirectory, HlslShaderBindingEmitter.GetFileName(model)),
            HlslShaderBindingEmitter.Emit(model)
        );
        
        return true;
    }
}
