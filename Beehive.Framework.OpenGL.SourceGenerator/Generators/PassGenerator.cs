using Beehive.Framework.OpenGL.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.OpenGL.SourceGenerator.Generators;

[Generator]
public class PassGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var provider = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".pass.xml"))
            .Select(static (file, _) => XmlSourceText.Parse(file));

        // Produced by CompileOpenGLPassShadersTask before CoreCompile. Missing in
        // design-time builds, in which case the emitter falls back to its defaults.
        var bindingMaps = context.AdditionalTextsProvider
            .Where(static file => file.EndsWithExtension(".glbindings"))
            .Select(static (file, cancellationToken) => CombinedSamplerBindingMap.TryParse(file, cancellationToken))
            .Where(static map => map is not null)
            .Collect();

        context.RegisterImplementationSourceOutput(
            provider.Combine(bindingMaps).Combine(context.CompilationProvider),
            static (context, data) =>
            {
                var ((parseResult, maps), compilation) = data;
                GeneratorRunningContext runningContext = new(context, compilation);

                if (!parseResult.Success) return;
                if (!SchemaParser.TryParse(parseResult.XmlSourceText.Document, out RenderPassModel? passModel)) return;

                string passClass = passModel!.Class.TrimGlobalPrefix();
                CombinedSamplerBindingMap? bindingMap = null;

                foreach (var map in maps)
                {
                    if (map is not null && string.Equals(map.PassClass, passClass, StringComparison.Ordinal))
                    {
                        bindingMap = map;
                        break;
                    }
                }

                runningContext.Run(() =>
                {
                    var classSymbol = runningContext.GetSymbol(passModel.Class);

                    runningContext.SourceProductionContext.AddSource(
                        hintName: $"{classSymbol.ToDisplayString()}.GL.g.cs",
                        source: PassEmitter.Emit(passModel, runningContext, bindingMap).BuildNode());
                });
            });
    }
}
