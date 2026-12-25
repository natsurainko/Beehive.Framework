using System.Collections.Immutable;
using Beehive.Framework.Metal.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.Metal.SourceGenerator.Generators;

[Generator]
public sealed class PipelineGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var passDefinitions = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pass.xml"))
            .Select(static (file, _) => ParsePass(file))
            .Collect()
            .Select(static (passes, _) => IndexPasses(passes));

        var pipelineFiles = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pipeline.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file));

        var inputs = pipelineFiles.Combine(passDefinitions).Combine(context.CompilationProvider);
        context.RegisterImplementationSourceOutput(inputs, static (output, data) =>
        {
            var ((result, byPath), compilation) = data;
            if (!result.Success) return;
            if (!SchemaParser.TryParse(result.XmlSourceText.Document, out RenderPipelineModel? model) || model is null) return;

            GeneratorRunningContext runningContext = new(output, compilation);
            runningContext.Run(() =>
            {
                string directory = Path.GetDirectoryName(PathHelper.GetFullPath(result.XmlSourceText.Path)) ?? string.Empty;
                var definitions = ImmutableDictionary.CreateBuilder<string, RenderPassModel>(StringComparer.Ordinal);
                foreach (var pass in model.Passes.RenderPasses)
                {
                    string path = PathHelper.ResolvePath(directory, pass.Definition);
                    if (!byPath.TryGetValue(path, out var definition)) return;

                    definitions[pass.Id] = definition;
                }

                output.AddSource($"{model.Class.TrimGlobalPrefix()}.Metal.g.cs",
                    PipelineEmitter.Emit(model, definitions.ToImmutable(), runningContext).BuildNode());
            });
        });
    }

    private static (string Path, RenderPassModel Definition)? ParsePass(AdditionalText file)
    {
        var result = XmlSourceText.Parse(file);
        if (!result.Success) return null;
        if (!SchemaParser.TryParse(result.XmlSourceText.Document, out RenderPassModel? definition) || definition is null) return null;

        return (PathHelper.GetFullPath(result.XmlSourceText.Path), definition);
    }

    private static ImmutableDictionary<string, RenderPassModel> IndexPasses(
        ImmutableArray<(string Path, RenderPassModel Definition)?> passes)
    {
        var definitions = ImmutableDictionary.CreateBuilder<string, RenderPassModel>(PathHelper.Comparer);
        foreach (var pass in passes)
        {
            if (pass is { } entry)
                definitions[entry.Path] = entry.Definition;
        }

        return definitions.ToImmutable();
    }
}
