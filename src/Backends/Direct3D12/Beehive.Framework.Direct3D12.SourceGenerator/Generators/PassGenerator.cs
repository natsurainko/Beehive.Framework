using Beehive.Framework.Direct3D12.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Generators;

[Generator]
public class PassGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var provider = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pass.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file));

        context.RegisterImplementationSourceOutput(provider.Combine(context.CompilationProvider), static (context, data) =>
        {
            (XmlSourceText.ParseResult parseResult, Compilation compilation) = data;
            GeneratorRunningContext runningContext = new(context, compilation);

            if (!parseResult.Success) return;
            if (!SchemaParser.TryParse(parseResult.XmlSourceText.Document, out RenderPassModel? passModel)) return;

            runningContext.Run(() =>
            {
                var classSymbol = runningContext.GetSymbol(passModel!.Class);

                runningContext.SourceProductionContext.AddSource(
                    hintName: $"{classSymbol.ToDisplayString()}.D3D12.g.cs",
                    source: PassEmitter.Emit(passModel, runningContext).BuildNode());
            });
        });
    }
}
