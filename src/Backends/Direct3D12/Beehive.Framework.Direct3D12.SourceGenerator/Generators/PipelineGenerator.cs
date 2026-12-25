using System.Collections.Immutable;
using Beehive.Framework.Direct3D12.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Generators;

[Generator]
public class PipelineGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var passFiles = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pass.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file))
            .Collect();

        var pipelineFiles = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pipeline.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file));

        var inputs = pipelineFiles
            .Combine(context.CompilationProvider)
            .Combine(passFiles);

        context.RegisterImplementationSourceOutput(inputs, static (context, data) =>
        {
            ((XmlSourceText.ParseResult parseResult, Compilation compilation), ImmutableArray<XmlSourceText.ParseResult> passResults) = data;
            GeneratorRunningContext runningContext = new(context, compilation);

            if (!parseResult.Success) return;
            if (!SchemaParser.TryParse(parseResult.XmlSourceText.Document, out RenderPipelineModel? pipelineModel)) return;

            runningContext.Run(() =>
            {
                var pipeline = pipelineModel!;

                // Pass definitions are validated by the Common analyzers, so only
                // successful parses can match an instance definition path.
                var passDefinitions = ImmutableDictionary.CreateBuilder<string, RenderPassModel>(PathHelper.Comparer);

                foreach (var passResult in passResults)
                {
                    if (!passResult.Success) continue;
                    if (!SchemaParser.TryParse(passResult.XmlSourceText.Document, out RenderPassModel? definition)) continue;

                    passDefinitions[PathHelper.GetFullPath(passResult.XmlSourceText.Path)] = definition!;
                }

                var baseDirectory = Path.GetDirectoryName(PathHelper.GetFullPath(parseResult.XmlSourceText.Path)) ?? string.Empty;
                var definitions = ImmutableDictionary.CreateBuilder<string, RenderPassModel>(StringComparer.Ordinal);

                foreach (var pass in pipeline.Passes.RenderPasses)
                {
                    var definitionPath = PathHelper.ResolvePath(baseDirectory, pass.Definition);
                    if (!passDefinitions.TryGetValue(definitionPath, out var definition)) return;

                    definitions[pass.Id] = definition;
                }

                var classSymbol = runningContext.GetSymbol(pipeline.Class);

                runningContext.SourceProductionContext.AddSource(
                    hintName: $"{classSymbol.ToDisplayString()}.D3D12.g.cs",
                    source: PipelineEmitter.Emit(pipeline, definitions.ToImmutable(), runningContext).BuildNode());
            });
        });
    }
}
