namespace Beehive.Framework.SourceGenerator.Common.Diagnostics;

public static class XmlDiagnostics
{
    public static readonly DiagnosticDescriptor XmlParseFailed = new(
        id: "BFG0001",
        title: "XML parsing failed",
        messageFormat: "Failed to parse XML file '{0}': {1}",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The additional file does not contain well-formed XML. Check the XML syntax.");

    public static readonly DiagnosticDescriptor XmlSchemaValidationFailed = new(
        id: "BFG0002",
        title: "XML schema validation failed",
        messageFormat: "XML file '{0}' does not conform to the schema: {1}",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The additional XML file does not conform to the rendering pipeline schema. Check its elements, attributes, and constraints.");
    
    public static readonly DiagnosticDescriptor UnexpectedRoot = new(
        id: "BFG0003",
        title: "Unexpected XML root",
        messageFormat: "Expected root element '{0}', but found '{1}'.",
        category: "BFG",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Use the root element required by this parser.");
}
