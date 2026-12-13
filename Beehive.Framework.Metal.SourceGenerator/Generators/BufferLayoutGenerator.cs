using Beehive.Framework.Metal.SourceGenerator.Emitters;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Generators;

[Generator]
public sealed class BufferLayoutGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var layouts = context.SyntaxProvider.ForAttributeWithMetadataName(
            BufferLayoutModel.BufferLayoutQualifiedAttributeName,
            static (node, _) => node is ClassDeclarationSyntax,
            static (attribute, _) => (INamedTypeSymbol)attribute.TargetSymbol);

        var inputs = layouts.Combine(context.CompilationProvider);
        context.RegisterImplementationSourceOutput(inputs, static (output, data) =>
        {
            var (symbol, compilation) = data;
            GeneratorRunningContext runningContext = new(output, compilation);
            runningContext.Run(() =>
            {
                var model = BufferLayoutModel.Parse(symbol, runningContext.GetNumericsSymbols(), runningContext.CancellationToken);
                output.AddSource($"{symbol.ToDisplayString()}.Metal.g.cs", BufferLayoutEmitter.Emit(symbol, model).BuildNode());
            });
        });
    }
}
