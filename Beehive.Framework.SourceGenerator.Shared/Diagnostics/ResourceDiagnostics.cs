namespace Beehive.Framework.SourceGenerator.Shared.Diagnostics;

public static class ResourceDiagnostics
{
    public static readonly DiagnosticDescriptor MissingFixedSize = new(
        id: "BFG0201",
        title: "Fixed texture size is missing",
        messageFormat: "Texture '{0}' uses NoResize and must specify both Width and Height",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Fixed-size textures require explicit dimensions.");

    public static readonly DiagnosticDescriptor InvalidDimension = new(
        id: "BFG0202",
        title: "Texture dimension is out of range",
        messageFormat: "Attribute '{0}' has value '{1}'; a positive UInt32 value is required",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The model stores texture dimensions as UInt32.");
}
