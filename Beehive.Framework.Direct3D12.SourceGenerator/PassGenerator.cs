using Beehive.Framework.Direct3D12.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Common.Diagnostics;
using Beehive.Framework.SourceGenerator.Common.Helpers;
using Beehive.Framework.SourceGenerator.Common.Models;

namespace Beehive.Framework.Direct3D12.SourceGenerator;

[Generator]
public class PassGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var xmlFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".pass.xml", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, token) => (Path: file.Path, Text: file.GetText(token)))
            .Where(static item => item.Text is not null)
            .Select(static (item, token) =>
            {
                token.ThrowIfCancellationRequested();

                var text = item.Text!;
                var (document, exception) = XmlHelper.TryParse(text.ToString());

                return (item.Path, text, document, exception);
            });

        context.RegisterSourceOutput(xmlFiles.Combine(context.CompilationProvider), static (context, data) =>
        {
            (XmlFile xmlFile, Compilation compilation) = data;
            
            if (xmlFile.Exception is not null)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        XmlDiagnostics.XmlParseFailed,
                        XmlHelper.CreateLocation(xmlFile.Path, xmlFile.Text, xmlFile.Exception!),
                        xmlFile.Exception!.Message));
                
                return;
            }

            if (!RenderPassModel.TryParse(xmlFile, compilation, context, out var passModel)) return;
            
            context.AddSource(
                hintName: $"{passModel!.Class.ToDisplayString()}.D3D12.g.cs",
                source: PassEmitter.Emit(passModel).ToFullString());
        });
    }
}
