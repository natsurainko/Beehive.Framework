namespace Beehive.Framework.SourceGenerator.Common.Diagnostics;

public static class RenderGraphDiagnostics
{
    public static readonly DiagnosticDescriptor PassNotFound = new(
        id: "BFG0501",
        title: "Referenced pass not found",
        messageFormat: "Pass '{0}' references pass '{1}', which is not available in the pipeline graph",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A dependency edge cannot be constructed because its source pass is unavailable.");
    
    public static readonly DiagnosticDescriptor DependencyCycle = new(
        id: "BFG0502",
        title: "Pass dependency cycle",
        messageFormat: "The pipeline graph contains a pass dependency cycle: {0}",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Explicit dependencies and source-pass bindings must form an acyclic graph before an execution order can be produced.");

    public static readonly DiagnosticDescriptor AmbiguousExecutionOrder = new(
        id: "BFG0503",
        title: "Pass execution order is not unique",
        messageFormat: "The pipeline graph has multiple valid execution orders. The first ambiguous group is: {0}. Ready passes are selected by ordinal pass ID order; add dependencies if their relative order matters.",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "More than one pass is ready at the same sorting step. The selected execution order is deterministic, but is not uniquely determined by the declared dependencies.");
}
