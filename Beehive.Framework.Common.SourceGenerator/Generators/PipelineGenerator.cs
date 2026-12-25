using Beehive.Framework.Common.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.Common.SourceGenerator.Generators;

[Generator]
public class PipelineGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var provider = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pipeline.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file));

        context.RegisterSourceOutput(provider.Combine(context.CompilationProvider), static (context, data) =>
        {
            (XmlSourceText.ParseResult parseResult, Compilation compilation) = data;
            GeneratorRunningContext runningContext = new(context, compilation);

            if (!parseResult.Success) return;
            if (!SchemaParser.TryParse(parseResult.XmlSourceText.Document, out RenderPipelineModel? pipelineModel)) return;

            runningContext.Run(() =>
            {
                var classSymbol = runningContext.GetSymbol(pipelineModel!.Class);
                
                runningContext.SourceProductionContext.AddSource(
                    hintName: $"{classSymbol.ToDisplayString()}.Common.g.cs",
                    source: PipelineEmitter.Emit(pipelineModel, classSymbol).BuildNode());
            });
        });
    }
}
