namespace Beehive.Framework.SourceGenerator.Shared.Diagnostics;

public static class RenderPassDiagnostics
{
    public static readonly DiagnosticDescriptor DuplicateTarget = new(
        id: "BFG0301",
        title: "Duplicate render target",
        messageFormat: "Resource '{0}' is referenced by more than one target in this pass",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A pass must not declare the same target resource more than once.");

    public static readonly DiagnosticDescriptor ResourceTypeMismatch = new(
        id: "BFG0302",
        title: "Resource type mismatch",
        messageFormat: "'{0}' references resource '{1}' of type '{2}', but requires '{3}'",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Check the resource or parameter type used by this declaration.");
}
