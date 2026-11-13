using Beehive.Framework.Common.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared;
using Beehive.Framework.SourceGenerator.Shared.Helpers;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.Common.SourceGenerator;

[Generator]
public class BufferLayoutGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var bufferLayouts = context.SyntaxProvider.ForAttributeWithMetadataName(
            Constants.BufferLayoutQualifiedAttributeName,
            static (node, _) => node is ClassDeclarationSyntax,
            static (context, _) => (INamedTypeSymbol)context.TargetSymbol);
        
        context.RegisterSourceOutput(bufferLayouts.Combine(context.CompilationProvider), static (context, data) =>
        {
            INamedTypeSymbol typeSymbol = data.Left;
            Compilation compilation = data.Right;
            DiagnosticsCollection diagnostics = new();
            
            var model = BufferLayoutModel.Parse(typeSymbol, Constants.GetNumericsSymbols(compilation),diagnostics, context.CancellationToken);
            if (!diagnostics.Diagnose(context)) return;

            context.AddSource(
                $"{typeSymbol.ToDisplayString()}.Common.g.cs",
                BufferLayoutEmitter.Emit(typeSymbol, model).ToFullString());
        });
    }
}
