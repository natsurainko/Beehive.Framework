namespace Beehive.Framework.SourceGenerator.Shared.Diagnostics;

public static class BufferLayoutDiagnostics
{
    public static readonly DiagnosticDescriptor InvalidLayout = new(
        id: "BFL0001",
        title: "Invalid buffer layout",
        messageFormat: "{0}",
        category: "BFL",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
