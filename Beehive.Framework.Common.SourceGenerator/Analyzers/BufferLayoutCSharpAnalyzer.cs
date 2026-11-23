using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Common.SourceGenerator.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BufferLayoutCSharpAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor InvalidBufferLayout = new(
        id: "BFL0001",
        title: "Invalid BufferLayout",
        messageFormat: "Buffer layout type '{0}' is invalid: {1}",
        category: "BFL",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "BufferLayout classes must only contain supported fields.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [InvalidBufferLayout];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);

        context.RegisterCompilationStartAction(compilationContext =>
        {
            var layoutAttribute = compilationContext.Compilation.GetTypeByMetadataName(
                BufferLayoutModel.BufferLayoutQualifiedAttributeName);
            if (layoutAttribute is null) return;

            var numericsSymbols = BufferLayoutModel.GetNumericsSymbols(compilationContext.Compilation);
            compilationContext.RegisterSymbolAction(
                symbolContext => AnalyzeType(symbolContext, layoutAttribute, numericsSymbols),
                SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(
        SymbolAnalysisContext context,
        INamedTypeSymbol layoutAttribute,
        ImmutableDictionary<string, INamedTypeSymbol> numericsSymbols)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !type.HasAttribute(layoutAttribute)) return;

        foreach (var property in type.GetMembers()
                     .OfType<IPropertySymbol>()
                     .Where(property => !property.IsStatic && !property.IsImplicitlyDeclared))
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            if (!TryValidateField(property, layoutAttribute, numericsSymbols, context.CancellationToken, out var error))
                Report(context, type, property, error);
        }
    }

    private static bool TryValidateField(
        IPropertySymbol property,
        INamedTypeSymbol layoutAttribute,
        ImmutableDictionary<string, INamedTypeSymbol> numericsSymbols,
        CancellationToken cancellationToken,
        out string error)
    {
        error = "";

        if (property.IsIndexer ||
            property.ExplicitInterfaceImplementations.Length != 0 ||
            property.ReturnsByRef ||
            property.ReturnsByRefReadonly ||
            property.Name == "Layout")
        {
            error = "This property cannot be represented as a layout field.";
            return false;
        }

        var span = property.Type as INamedTypeSymbol;
        if (span is not null &&
            !(span is { IsRefLikeType: true, Name: "Span", TypeArguments.Length: 1 } &&
              span.ContainingNamespace.ToDisplayString() == "System"))
        {
            span = null;
        }

        var sourceType = span?.TypeArguments[0] ?? property.Type;
        if (!TryResolveFieldType(sourceType, layoutAttribute, numericsSymbols, out var type))
        {
            error = $"Type '{sourceType.ToDisplayString()}' is not supported. " +
                    "Use float, Vector2/3/4, Matrix4x4, or a [BufferLayout] class.";
            return false;
        }

        if (type == FieldTypeKind.Layout &&
            ContainsCycle(
                (INamedTypeSymbol)sourceType,
                layoutAttribute,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                cancellationToken))
        {
            error = "BufferLayout types cannot contain recursive layout references.";
            return false;
        }

        if (span != null)
        {
            if (type is not (FieldTypeKind.Vector4 or FieldTypeKind.Matrix4x4 or FieldTypeKind.Layout))
            {
                error = "Array elements must be Vector4, Matrix4x4, or a [BufferLayout] class.";
                return false;
            }

            var attribute = property.GetAttributes().FirstOrDefault(candidate =>
                candidate.AttributeClass?.ToDisplayString() == BufferLayoutModel.BufferArrayLengthQualifiedAttributeName);

            if (attribute is null ||
                attribute.ConstructorArguments.Length != 1 ||
                attribute.ConstructorArguments[0].Value is not int length ||
                length <= 0)
            {
                error = "Arrays require [BufferArrayLength(N)] with N > 0.";
                return false;
            }
        }

        return true;
    }

    private static bool TryResolveFieldType(
        ITypeSymbol sourceType,
        INamedTypeSymbol layoutAttribute,
        ImmutableDictionary<string, INamedTypeSymbol> numericsSymbols,
        out FieldTypeKind type)
    {
        type = default;

        foreach (var valueType in BufferLayoutModel.BufferFieldValueTypes)
        {
            if (numericsSymbols.TryGetValue(valueType.Key, out var numericType) &&
                SymbolEqualityComparer.Default.Equals(sourceType, numericType))
            {
                type = valueType.Kind;
                return true;
            }
        }

        if (sourceType is not INamedTypeSymbol { TypeKind: TypeKind.Class } layoutType ||
            !layoutType.HasAttribute(layoutAttribute))
            return false;

        type = FieldTypeKind.Layout;
        return true;
    }

    private static bool ContainsCycle(
        INamedTypeSymbol type,
        INamedTypeSymbol layoutAttribute,
        HashSet<ISymbol> active,
        HashSet<ISymbol> complete,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = type.OriginalDefinition;
        if (!active.Add(key)) return true;

        if (complete.Contains(key))
        {
            active.Remove(key);
            return false;
        }

        foreach (var property in type.GetMembers()
                     .OfType<IPropertySymbol>()
                     .Where(property => !property.IsStatic))
        {
            var nextType = property.Type is IArrayTypeSymbol array
                ? array.ElementType
                : property.Type;

            if (nextType is INamedTypeSymbol named &&
                named.HasAttribute(layoutAttribute) &&
                ContainsCycle(named, layoutAttribute, active, complete, cancellationToken))
            {
                return true;
            }
        }

        active.Remove(key);
        complete.Add(key);
        return false;
    }

    private static void Report(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        IPropertySymbol property,
        string message)
    {
        var location = property.Locations.FirstOrDefault(location => location.IsInSource)
                       ?? type.Locations.FirstOrDefault(location => location.IsInSource)
                       ?? Location.None;

        context.ReportDiagnostic(Diagnostic.Create(
            InvalidBufferLayout,
            location,
            type.ToDisplayString(),
            message
        ));
    }
}
