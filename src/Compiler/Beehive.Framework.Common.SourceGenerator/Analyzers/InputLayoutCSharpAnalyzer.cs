using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Common.SourceGenerator.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InputLayoutCSharpAnalyzer : DiagnosticAnalyzer
{
    private const string StructLayoutAttributeName = "System.Runtime.InteropServices.StructLayoutAttribute";

    private static readonly DiagnosticDescriptor InvalidInputLayout = new(
        id: "BFI0001",
        title: "Invalid InputLayout",
        messageFormat: "Input layout type '{0}' is invalid: {1}",
        category: "BFI",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "InputLayout structs must only contain supported fields annotated with InputSemanticsAttribute.");

    private static readonly DiagnosticDescriptor MissingSequentialLayout = new(
        id: "BFI0002",
        title: "InputLayout struct is not sequential",
        messageFormat: "Input layout type '{0}' should be annotated with [StructLayout(LayoutKind.Sequential)]",
        category: "BFI",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "InputLayout structs are marshaled by field offset; a sequential layout ensures the C# memory layout matches the generated vertex input descriptions.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [InvalidInputLayout, MissingSequentialLayout];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);

        context.RegisterCompilationStartAction(compilationContext =>
        {
            var layoutAttribute = compilationContext.Compilation.GetTypeByMetadataName(
                InputLayoutModel.InputLayoutQualifiedAttributeName);
            if (layoutAttribute is null) return;

            var semanticsAttribute = compilationContext.Compilation.GetTypeByMetadataName(
                InputLayoutModel.InputSemanticsQualifiedAttributeName);
            var structLayoutAttribute = compilationContext.Compilation.GetTypeByMetadataName(
                StructLayoutAttributeName);
            var numericsSymbols = compilationContext.Compilation.GetNumericsSymbols();

            compilationContext.RegisterSymbolAction(
                symbolContext => AnalyzeType(
                    symbolContext,
                    layoutAttribute,
                    semanticsAttribute,
                    structLayoutAttribute,
                    numericsSymbols),
                SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(
        SymbolAnalysisContext context,
        INamedTypeSymbol layoutAttribute,
        INamedTypeSymbol? semanticsAttribute,
        INamedTypeSymbol? structLayoutAttribute,
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Struct || !type.HasAttribute(layoutAttribute)) return;

        if (!HasSequentialLayout(type, structLayoutAttribute))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                MissingSequentialLayout,
                GetLocation(type, type),
                type.ToDisplayString()
            ));
        }

        // Properties never participate in the input layout; require fields instead.
        foreach (var property in type.GetMembers()
                     .OfType<IPropertySymbol>()
                     .Where(property => !property.IsStatic && !property.IsImplicitlyDeclared))
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            Report(context, type, property,
                "Input layout members must be fields; properties cannot be used as input elements.");
        }

        foreach (var field in type.GetMembers()
                     .OfType<IFieldSymbol>()
                     .Where(field => !field.IsStatic && !field.IsImplicitlyDeclared))
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            if (!TryValidateField(field, semanticsAttribute, numericsSymbols, out var error))
                Report(context, type, field, error);
        }
    }

    private static bool TryValidateField(
        IFieldSymbol field,
        INamedTypeSymbol? semanticsAttribute,
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols,
        out string error)
    {
        error = "";

        if (!numericsSymbols.TryGetValue(field.Type, out var type) ||
            type is not ("float" or "float2" or "float3" or "float4" or "uint"))
        {
            error = $"Type '{field.Type.ToDisplayString()}' is not supported. " +
                    "Use float, Vector2, Vector3, Vector4, or uint.";
            return false;
        }

        if (semanticsAttribute is not null &&
            !field.GetAttributes().Any(attribute =>
                SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, semanticsAttribute)))
        {
            error = "The field must be annotated with [InputSemantics(...)].";
            return false;
        }

        return true;
    }

    private static bool HasSequentialLayout(
        INamedTypeSymbol type,
        INamedTypeSymbol? structLayoutAttribute)
    {
        // If System.Runtime.InteropServices is unavailable the check cannot be performed.
        if (structLayoutAttribute is null) return true;

        return type.GetAttributes().Any(attribute =>
            SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, structLayoutAttribute) &&
            attribute.ConstructorArguments.Length == 1 &&
            attribute.ConstructorArguments[0].Value is int kind &&
            kind == (int)LayoutKind.Sequential);
    }

    private static void Report(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        ISymbol member,
        string message)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            InvalidInputLayout,
            GetLocation(type, member),
            type.ToDisplayString(),
            message
        ));
    }

    private static Location GetLocation(INamedTypeSymbol type, ISymbol member)
    {
        return member.Locations.FirstOrDefault(location => location.IsInSource)
               ?? type.Locations.FirstOrDefault(location => location.IsInSource)
               ?? Location.None;
    }
}
