using Beehive.Framework.Metal.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.Metal.SourceGenerator.Generators;

[Generator]
public sealed class PassGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var passFiles = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pass.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file));

        var inputs = passFiles.Combine(context.CompilationProvider);
        context.RegisterImplementationSourceOutput(inputs, static (output, data) =>
        {
            var (result, compilation) = data;
            if (!result.Success) return;
            if (!SchemaParser.TryParse(result.XmlSourceText.Document, out RenderPassModel? model) || model is null) return;

            GeneratorRunningContext runningContext = new(output, compilation);
            runningContext.Run(() => output.AddSource($"{model.Class.TrimGlobalPrefix()}.Metal.g.cs",
                PassEmitter.Emit(model, runningContext).BuildNode()));
        });
    }
}
