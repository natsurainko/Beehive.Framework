using Beehive.Framework.Direct3D12.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Generators;

[Generator]
public class BufferLayoutGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var bufferLayouts = context.SyntaxProvider.ForAttributeWithMetadataName(
            BufferLayoutModel.BufferLayoutQualifiedAttributeName,
            static (node, _) => node is ClassDeclarationSyntax,
            static (context, _) => (INamedTypeSymbol)context.TargetSymbol);

        context.RegisterImplementationSourceOutput(bufferLayouts.Combine(context.CompilationProvider), static (context, data) =>
        {
            INamedTypeSymbol typeSymbol = data.Left;
            Compilation compilation = data.Right;
            GeneratorRunningContext runningContext = new(context, compilation);

            runningContext.Run(() =>
            {
                var model = BufferLayoutModel.Parse(
                    typeSymbol,
                    runningContext.GetNumericsSymbols(),
                    runningContext.CancellationToken);

                runningContext.SourceProductionContext.AddSource(
                    $"{typeSymbol.ToDisplayString()}.D3D12.g.cs",
                    BufferLayoutEmitter.Emit(typeSymbol, model).BuildNode());
            });
        });
    }
}
