namespace Beehive.Framework.SourceGenerator.Shared.Diagnostics;

public static class RenderPipelineDiagnostics
{
    public static readonly DiagnosticDescriptor DefinitionNotFound = new(
        id: "BFG0401",
        title: "Pass definition not found",
        messageFormat: "Pass definition '{0}' was not found in the supplied pass files",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Include the referenced XML file in AdditionalFiles.");

    public static readonly DiagnosticDescriptor InvalidDefinition = new(
        id: "BFG0402",
        title: "Invalid pass definition",
        messageFormat: "Pass definition '{0}' contains errors and cannot be used by this pipeline",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Validate the referenced pass separately to see its detailed diagnostics.");

    public static readonly DiagnosticDescriptor InvalidDefinitionPath = new(
        id: "BFG0403",
        title: "Invalid pass definition path",
        messageFormat: "Pass definition path '{0}' is invalid: {1}",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Use a valid local path relative to the pipeline file.");

    public static readonly DiagnosticDescriptor InvalidBindingSource = new(
        id: "BFG0404",
        title: "Invalid binding source",
        messageFormat: "Binding '{0}' must specify either Resource, or both SourcePass and Output",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "These two source forms are mutually exclusive.");

    public static readonly DiagnosticDescriptor UnknownParameter = new(
        id: "BFG0405",
        title: "Unknown pass parameter",
        messageFormat: "Pass '{0}' does not declare parameter '{1}'",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Binding names must match parameters in the referenced pass definition.");

    public static readonly DiagnosticDescriptor MissingParameterBinding = new(
        id: "BFG0406",
        title: "Missing parameter binding",
        messageFormat: "Pass '{0}' has no binding for parameter '{1}'",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Each declared parameter requires an instance binding.");

    public static readonly DiagnosticDescriptor UnknownOutput = new(
        id: "BFG0407",
        title: "Unknown pass output",
        messageFormat: "Pass '{0}' does not declare output '{1}'",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Output names must match outputs in the referenced source pass definition.");

    public static readonly DiagnosticDescriptor BindingTypeMismatch = new(
        id: "BFG0408",
        title: "Binding type mismatch",
        messageFormat: "Binding '{0}' expects '{1}', but its source provides '{2}'",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The parameter and the source must declare the same resource type.");

    public static readonly DiagnosticDescriptor DependencyCycle = new(
        id: "BFG0409",
        title: "Pass dependency cycle",
        messageFormat: "Pass dependency cycle detected: {0}",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Explicit dependencies and SourcePass bindings must form an acyclic graph.");

    public static readonly DiagnosticDescriptor DuplicateDefinitionPath = new(
        id: "BFG0410",
        title: "Duplicate pass definition path",
        messageFormat: "More than one supplied pass file resolves to '{0}'",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Pass definition paths must be unique after normalization.");
}
