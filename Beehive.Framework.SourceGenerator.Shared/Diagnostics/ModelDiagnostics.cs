namespace Beehive.Framework.SourceGenerator.Shared.Diagnostics;

public static class ModelDiagnostics
{
    public static readonly DiagnosticDescriptor ClassNotFound = new(
        id: "BFG0101",
        title: "C# type not found",
        messageFormat: "The C# type '{0}' could not be resolved in the current compilation.",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Class must name a resolvable type using its metadata name.");
}
