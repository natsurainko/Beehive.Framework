using Beehive.Framework.Direct3D12.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Common.Diagnostics;
using Beehive.Framework.SourceGenerator.Common.Helpers;
using Beehive.Framework.SourceGenerator.Common.Models;

namespace Beehive.Framework.Direct3D12.SourceGenerator;

[Generator]
public class PipelineGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var passXmlFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".pass.xml", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, token) => (Path: file.Path, Text: file.GetText(token)))
            .Where(static item => item.Text is not null)
            .Select(static (item, token) =>
            {
                token.ThrowIfCancellationRequested();

                var text = item.Text!;
                var (document, exception) = XmlHelper.TryParse(text.ToString());

                return (item.Path, text, document, exception);
            })
            .Collect();
        
        var pipelineXmlFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".pipeline.xml", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, token) => (Path: file.Path, Text: file.GetText(token)))
            .Where(static item => item.Text is not null)
            .Select(static (item, token) =>
            {
                token.ThrowIfCancellationRequested();

                var text = item.Text!;
                var (document, exception) = XmlHelper.TryParse(text.ToString());

                return (item.Path, text, document, exception);
            });

        var inputs = pipelineXmlFiles
            .Combine(context.CompilationProvider)
            .Combine(passXmlFiles);
        
        context.RegisterSourceOutput(inputs, static (context, data) =>
        {
            ((XmlFile xmlFile, Compilation compilation), ImmutableArray<XmlFile> passFiles) = data;

            if (xmlFile.Exception is not null)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        XmlDiagnostics.XmlParseFailed,
                        XmlHelper.CreateLocation(xmlFile.Path, xmlFile.Text, xmlFile.Exception!),
                        xmlFile.Exception!.Message));
                
                return;
            }

            if (!RenderPipelineModel.TryParse(xmlFile, passFiles, compilation, context, out var pipelineModel)) return;
            
            context.AddSource(
                hintName: $"{pipelineModel!.Class.ToDisplayString()}.D3D12.g.cs",
                source: PipelineEmitter.Emit(pipelineModel, context, compilation).ToFullString());
        });
    }
}
