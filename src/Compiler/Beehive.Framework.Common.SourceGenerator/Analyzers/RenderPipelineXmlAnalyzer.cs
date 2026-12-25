using System.Collections.Immutable;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Beehive.Framework.SourceGenerator.Shared.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Helpers;
using static Beehive.Framework.Common.SourceGenerator.AnalyzerHelper;

// This analyzer intentionally checks referenced pass definition files on disk.
#pragma warning disable RS1035

namespace Beehive.Framework.Common.SourceGenerator.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public partial class RenderPipelineXmlAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => AllDiagnostics;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // Perform an independent analysis for each pipeline.xml
        context.RegisterAdditionalFileAction(AnalyzeFile);
    }

    private void AnalyzeFile(AdditionalFileAnalysisContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();

        // Skip non-pipeline.xml files
        if (!context.AdditionalFile.EndsWithExtension(".pipeline.xml")) return;

        #region 1. Parse Xml Document
        XmlSourceText sourceText;
        {
            var parseResult = XmlSourceText.Parse(context.AdditionalFile);
            if (!parseResult.Success)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[XmlParsingFailed],
                    parseResult.GetExceptionLocation(),
                    parseResult.ParseException!.Message
                ));
                return;
            }

            sourceText = parseResult.XmlSourceText;
        }
        #endregion

        #region 2. Validate Xml Schema
        {
            bool valid = true;
            sourceText.Document.Validate(Schema.XmlSchema, (sender, args) =>
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                if (args.Severity == XmlSeverityType.Error) valid = false;

                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[XmlSchemaValidationFailed],
                    LocationExtensions.CreateLocation(sourceText, sender as IXmlLineInfo),
                    sourceText.Path, args.Message
                ));
            });
            if (!valid) return;
        }
        #endregion

        #region 3. Check Root Element
        {
            var root = sourceText.Document.Root;
            if (root is null || root.Name.LocalName != "RenderPipeline")
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[InvalidRootElement],
                    LocationExtensions.CreateLocation(sourceText, root),
                    sourceText.Path,
                    root?.Name.LocalName ?? "<null>"
                ));
                return;
            }
        }
        #endregion

        #region 4. Check RenderPipeline.Class
        {
            var root = sourceText.Document.Root!;
            var classAttr = root.Attribute("Class");
            if (classAttr is not null)
            {
                var symbol = context.Compilation.GetTypeByMetadataName(
                    classAttr.Value.Trim().TrimGlobalPrefix());
                if (symbol is null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticsById[ClassSymbolNotFound],
                        LocationExtensions.CreateLocation(sourceText, classAttr),
                        classAttr.Value
                    ));
                }
                else
                {
                    CheckRenderPipelineClass(context, sourceText, classAttr, symbol);
                }
            }
        }
        #endregion

        #region 5. Check RenderPipeline.Resources
        {
            var root = sourceText.Document.Root!;
            var resources = root.GetChild("RenderPipeline.Resources");
            if (resources is not null)
            {
                var bufferLayoutAttrType = context.Compilation.GetTypeByMetadataName(BufferLayoutAttributeName);

                foreach (var element in resources.Elements())
                {
                    context.CancellationToken.ThrowIfCancellationRequested();

                    switch (element.Name.LocalName)
                    {
                        case "Texture2D":
                        case "Texture2DArray":
                            CheckTextureResource(context, sourceText, element);
                            break;

                        case "ConstantBuffer":
                        case "StructuredBuffer":
                        case "RWStructuredBuffer":
                        {
                            var classAttr = element.Attribute("Class");
                            if (classAttr is null) break;

                            var symbol = context.Compilation.GetTypeByMetadataName(
                                classAttr.Value.Trim().TrimGlobalPrefix());
                            if (symbol is null)
                            {
                                context.ReportDiagnostic(Diagnostic.Create(
                                    DiagnosticsById[ClassSymbolNotFound],
                                    LocationExtensions.CreateLocation(sourceText, classAttr),
                                    classAttr.Value
                                ));
                                break;
                            }

                            CheckBufferClass(context, sourceText, classAttr, symbol, bufferLayoutAttrType);
                            break;
                        }
                    }
                }
            }
        }
        #endregion

        #region 6. Check RenderPipeline.Passes
        {
            var root = sourceText.Document.Root!;
            var passes = root.GetChild("RenderPipeline.Passes");
            if (passes is not null)
            {
                var pipelineDirectory = GetFileDirectory(context);

                foreach (var pass in passes.GetChildren("RenderPass"))
                {
                    context.CancellationToken.ThrowIfCancellationRequested();

                    CheckPassDefinition(context, sourceText, pass, pipelineDirectory);

                    var bindings = pass.GetChild("RenderPass.Bindings");
                    if (bindings is not null)
                    {
                        foreach (var binding in bindings.GetChildren("ResourceBinding"))
                        {
                            context.CancellationToken.ThrowIfCancellationRequested();
                            CheckResourceBinding(context, sourceText, binding);
                        }
                    }
                }
            }
        }
        #endregion

        #region 6.1 Check Texture Parameter Formats
        {
            var root = sourceText.Document.Root!;
            CheckTextureParameterFormats(context, sourceText, root, GetFileDirectory(context));
        }
        #endregion

        #region 7. Check RenderPipeline.Pass Graph
        {
            var root = sourceText.Document.Root!;
            var passes = root.GetChild("RenderPipeline.Passes");
            if (passes is not null)
            {
                CheckPassDependencyCycle(context, sourceText, passes.GetChildren("RenderPass"));
            }
        }
        #endregion

        #region 8. Check RenderPipeline.Present
        {
            // Reserved for future semantic checks of RenderPipeline.Present.
        }
        #endregion
    }
}

public partial class RenderPipelineXmlAnalyzer
{
    // Framework type metadata names.
    private const string RenderPipelineAttributeName = "Beehive.Framework.Generating.Rendering.RenderPipelineAttribute";
    private const string BufferLayoutAttributeName = "Beehive.Framework.Generating.Rendering.BufferLayoutAttribute";

    // Diagnostic IDs.
    private const string XmlParsingFailed               = "BFG0001";
    private const string XmlSchemaValidationFailed      = "BFG0002";
    private const string InvalidRootElement             = "BFG0016";
    private const string ClassSymbolNotFound            = "BFG0017";
    private const string MissingRenderPipelineAttribute = "BFG0018";
    private const string NotPartialClass                = "BFG0019";
    private const string BufferClassNotAbstract         = "BFG0021";
    private const string MissingBufferLayoutAttribute   = "BFG0022";
    private const string ResizeModeWithExplicitSize     = "BFG0023";
    private const string MissingFixedSize               = "BFG0024";
    private const string UnsupportedClearColor          = "BFG0025";
    private const string UnsupportedClearDepth          = "BFG0026";
    private const string UnsupportedClearStencil        = "BFG0027";
    private const string InvalidDefinitionPath          = "BFG0028";
    private const string DefinitionFileNotFound         = "BFG0029";
    private const string InvalidBindingSource           = "BFG0030";
    private const string DependencyCycle                = "BFG0031";
    private const string TextureFormatMismatch          = "BFG0032";

    private static readonly ImmutableDictionary<string, DiagnosticDescriptor> DiagnosticsById = new DiagnosticDescriptor[]
    {
        new(
            id: XmlParsingFailed,
            title: "XML parsing failed",
            messageFormat: "Failed to parse XML file '{0}': {1}",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The additional file does not contain well-formed XML. Check the XML syntax."
        ),
        new(
            id: XmlSchemaValidationFailed,
            title: "XML schema validation failed",
            messageFormat: "XML file '{0}' does not conform to the schema: {1}",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The additional XML file does not conform to the rendering pipeline schema. Check its elements, attributes, and constraints."
        ),
        new(
            id: InvalidRootElement,
            title: "Invalid root element",
            messageFormat: "The pipeline definition '{0}' must have 'RenderPipeline' as its root element, but found '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The .pipeline.xml file must use 'RenderPipeline' as its root element."
        ),
        new(
            id: ClassSymbolNotFound,
            title: "Class symbol not found",
            messageFormat: "Could not find type '{0}' referenced in the pipeline definition",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The class name specified in the XML could not be resolved to a type in the current compilation."
        ),
        new(
            id: MissingRenderPipelineAttribute,
            title: "Missing RenderPipelineAttribute",
            messageFormat: "Type '{0}' must be annotated with '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The RenderPipeline class must be annotated with the RenderPipelineAttribute."
        ),
        new(
            id: NotPartialClass,
            title: "Class is not partial",
            messageFormat: "Type '{0}' must be declared as a partial class",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The generator emits additional members for the target type, which requires it to be declared as partial."
        ),
        new(
            id: BufferClassNotAbstract,
            title: "Buffer class is not abstract",
            messageFormat: "Buffer layout type '{0}' must be declared as an abstract class",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Buffer resource classes (ConstantBuffer, StructuredBuffer, RWStructuredBuffer) must be abstract."
        ),
        new(
            id: MissingBufferLayoutAttribute,
            title: "Missing BufferLayoutAttribute",
            messageFormat: "Buffer layout type '{0}' must be annotated with '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Buffer resource classes (ConstantBuffer, StructuredBuffer, RWStructuredBuffer) must be annotated with BufferLayoutAttribute."
        ),
        new(
            id: ResizeModeWithExplicitSize,
            title: "Explicit size conflicts with ResizeToFrame",
            messageFormat: "Texture '{0}' uses ResizeMode='ResizeToFrame' and must not specify Width or Height",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "When ResizeMode is ResizeToFrame, the width and height follow the frame size and must not be explicitly specified."
        ),
        new(
            id: MissingFixedSize,
            title: "Fixed texture size is missing",
            messageFormat: "Texture '{0}' uses ResizeMode='NoResize' and must specify both Width and Height",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Fixed-size textures require explicit dimensions."
        ),
        new(
            id: UnsupportedClearColor,
            title: "OptimizeClearColor is not supported by format",
            messageFormat: "Texture '{0}' with format '{1}' does not support OptimizeClearColor",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Only color-capable formats can be cleared with a color value."
        ),
        new(
            id: UnsupportedClearDepth,
            title: "OptimizeClearDepth is not supported by format",
            messageFormat: "Texture '{0}' with format '{1}' does not support OptimizeClearDepth",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Only depth-capable formats can be cleared with a depth value."
        ),
        new(
            id: UnsupportedClearStencil,
            title: "OptimizeClearStencil is not supported by format",
            messageFormat: "Texture '{0}' with format '{1}' does not support OptimizeClearStencil",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Only stencil-capable formats can be cleared with a stencil value."
        ),
        new(
            id: InvalidDefinitionPath,
            title: "Invalid pass definition path",
            messageFormat: "Pass definition path '{0}' must reference a file ending with '.pass.xml'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Only .pass.xml files are treated as pass definitions."
        ),
        new(
            id: DefinitionFileNotFound,
            title: "Pass definition file not found",
            messageFormat: "Pass definition file '{0}' referenced by pass '{1}' was not found",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The Definition attribute must reference a .pass.xml file relative to the pipeline directory."
        ),
        new(
            id: InvalidBindingSource,
            title: "Invalid binding source",
            messageFormat: "Binding '{0}' must specify either Resource, or both SourcePass and Output",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "These two source forms are mutually exclusive."
        ),
        new(
            id: DependencyCycle,
            title: "Pass dependency cycle",
            messageFormat: "Pass dependency cycle detected: {0}",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Explicit dependencies and SourcePass bindings must form an acyclic graph."
        ),
        new(
            id: TextureFormatMismatch,
            title: "Texture format mismatch",
            messageFormat: "Texture parameter '{0}' of pass '{1}' declares format '{2}', but the bound texture has format '{3}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "A texture parameter must declare the same format as the texture it is bound to."
        ),
    }.ToImmutableDictionary(d => d.Id, StringComparer.Ordinal);

    private static readonly ImmutableArray<DiagnosticDescriptor> AllDiagnostics = [.. DiagnosticsById.Values];
}

public partial class RenderPipelineXmlAnalyzer
{
    // ---------------------------------------------------------------
    // Per-element checks
    // ---------------------------------------------------------------

    private static void CheckRenderPipelineClass(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XAttribute classAttr,
        INamedTypeSymbol symbol)
    {
        // Must carry [RenderPipeline].
        var renderPipelineAttrType = context.Compilation.GetTypeByMetadataName(RenderPipelineAttributeName);
        if (renderPipelineAttrType is not null && !symbol.HasAttribute(renderPipelineAttrType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[MissingRenderPipelineAttribute],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name,
                RenderPipelineAttributeName
            ));
        }

        // Must be partial.
        if (!symbol.IsPartial())
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[NotPartialClass],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name
            ));
        }
    }

    private static void CheckBufferClass(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XAttribute classAttr,
        INamedTypeSymbol symbol,
        INamedTypeSymbol? bufferLayoutAttrType)
    {
        // Must be an abstract class.
        if (symbol.TypeKind != TypeKind.Class || !symbol.IsAbstract)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[BufferClassNotAbstract],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name
            ));
        }

        // Must be partial.
        if (!symbol.IsPartial())
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[NotPartialClass],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name
            ));
        }

        // Must carry [BufferLayout].
        if (bufferLayoutAttrType is not null && !symbol.HasAttribute(bufferLayoutAttrType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[MissingBufferLayoutAttribute],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name,
                BufferLayoutAttributeName
            ));
        }
    }

    private static void CheckTextureResource(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XElement texture)
    {
        var id = texture.Attribute("Id")?.Value ?? "<unknown>";

        // ResizeMode = ResizeToFrame must not specify Width/Height.
        // ResizeMode = NoResize must specify both Width and Height.
        var resizeMode = texture.Attribute("ResizeMode")?.Value ?? "ResizeToFrame";
        var width = texture.Attribute("Width");
        var height = texture.Attribute("Height");

        if (resizeMode == "ResizeToFrame")
        {
            if (width is not null || height is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[ResizeModeWithExplicitSize],
                    LocationExtensions.CreateLocation(sourceText, width ?? height!),
                    id
                ));
            }
        }
        else if (resizeMode == "NoResize")
        {
            if (width is null || height is null)
            {
                IXmlLineInfo locationInfo = width ?? height ?? (IXmlLineInfo)texture;

                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[MissingFixedSize],
                    LocationExtensions.CreateLocation(sourceText, locationInfo),
                    id
                ));
            }
        }

        // Format-dependent clear capability.
        var format = texture.Attribute("Format")?.Value;
        if (format is null) return;

        var clearColorAttr = texture.Attribute("OptimizeClearColor");
        if (clearColorAttr is not null && !SupportsClearColor(format))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[UnsupportedClearColor],
                LocationExtensions.CreateLocation(sourceText, clearColorAttr),
                id, format
            ));
        }

        var clearDepthAttr = texture.Attribute("OptimizeClearDepth");
        if (clearDepthAttr is not null && !SupportsClearDepth(format))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[UnsupportedClearDepth],
                LocationExtensions.CreateLocation(sourceText, clearDepthAttr),
                id, format
            ));
        }

        var clearStencilAttr = texture.Attribute("OptimizeClearStencil");
        if (clearStencilAttr is not null && !SupportsClearStencil(format))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[UnsupportedClearStencil],
                LocationExtensions.CreateLocation(sourceText, clearStencilAttr),
                id, format
            ));
        }
    }

    private static void CheckTextureParameterFormats(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XElement root,
        string? pipelineDirectory)
    {
        var resources = root.GetChild("RenderPipeline.Resources");
        var passes = root.GetChild("RenderPipeline.Passes");
        if (resources is null || passes is null) return;

        // Formats of the texture resources declared by the pipeline.
        Dictionary<string, string> pipelineFormats = new(StringComparer.Ordinal);
        foreach (var resource in resources.Elements())
        {
            var id = resource.Attribute("Id")?.Value;
            var format = resource.Attribute("Format")?.Value;
            if (id is not null && format is not null)
                pipelineFormats[id] = format;
        }

        List<XElement> passElements = [.. passes.GetChildren("RenderPass")];
        Dictionary<string, XElement> passById = new(StringComparer.Ordinal);
        foreach (var pass in passElements)
        {
            if (pass.Attribute("Id")?.Value is { } id)
                passById[id] = pass;
        }

        Dictionary<string, XDocument?> definitions = new(StringComparer.Ordinal);

        XDocument? LoadDefinition(XElement pass)
        {
            var definitionPath = pass.Attribute("Definition")?.Value;
            if (definitionPath is null) return null;

            var path = ResolvePath(definitionPath, pipelineDirectory);
            if (path is null) return null;

            if (definitions.TryGetValue(path, out var cached)) return cached;

            try
            {
                cached = XDocument.Load(path);
            }
            catch
            {
                cached = null;
            }

            definitions[path] = cached;
            return cached;
        }

        string? ResolveBindingFormat(string passId, XElement binding, HashSet<string> visited)
        {
            // A pipeline resource carries its format directly.
            if (binding.Attribute("Resource")?.Value is { } pipelineResource)
            {
                return pipelineFormats.TryGetValue(pipelineResource, out var pipelineFormat)
                    ? pipelineFormat
                    : null;
            }

            var sourcePassId = binding.Attribute("SourcePass")?.Value;
            var outputName = binding.Attribute("Output")?.Value;
            if (sourcePassId is null || outputName is null) return null;
            if (!passById.TryGetValue(sourcePassId, out var sourcePass)) return null;

            var sourceDefinition = LoadDefinition(sourcePass);
            if (sourceDefinition?.Root is not { } sourceRoot) return null;

            var output = sourceRoot.GetChild("RenderPass.Outputs")?.Elements()
                .FirstOrDefault(element => element.Attribute("Name")?.Value == outputName);
            var declarationName = output?.Attribute("Resource")?.Value;
            if (declarationName is null) return null;

            var declaration = sourceRoot.GetChild("RenderPass.Resources")?.Elements()
                    .FirstOrDefault(element => element.Attribute("Id")?.Value == declarationName)
                ?? sourceRoot.GetChild("RenderPass.Parameters")?.Elements()
                    .FirstOrDefault(element => element.Attribute("Name")?.Value == declarationName);
            if (declaration is null) return null;

            if (declaration.Attribute("Format")?.Value is { } declarationFormat)
                return declarationFormat;

            // The output forwards an unformatted parameter; follow how its pass binds it.
            if (!visited.Add($"{sourcePassId}/{declarationName}")) return null;

            var sourceBinding = sourcePass.GetChild("RenderPass.Bindings")?.GetChildren("ResourceBinding")
                .FirstOrDefault(element => element.Attribute("Name")?.Value == declarationName);
            return sourceBinding is null
                ? null
                : ResolveBindingFormat(sourcePassId, sourceBinding, visited);
        }

        foreach (var pass in passElements)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            var passId = pass.Attribute("Id")?.Value;
            var definition = LoadDefinition(pass);
            if (passId is null || definition?.Root is not { } passRoot) continue;

            var parameters = passRoot.GetChild("RenderPass.Parameters");
            var bindings = pass.GetChild("RenderPass.Bindings");
            if (parameters is null || bindings is null) continue;

            foreach (var binding in bindings.GetChildren("ResourceBinding"))
            {
                var bindingName = binding.Attribute("Name")?.Value;
                var parameter = parameters.Elements().FirstOrDefault(element =>
                    element.Name.LocalName is "Texture2D" or "Texture2DArray" &&
                    element.Attribute("Name")?.Value == bindingName);
                if (parameter?.Attribute("Format")?.Value is not { } parameterFormat) continue;

                var sourceFormat = ResolveBindingFormat(
                    passId, binding, new HashSet<string>(StringComparer.Ordinal));
                if (sourceFormat is null || string.Equals(parameterFormat, sourceFormat, StringComparison.Ordinal))
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[TextureFormatMismatch],
                    LocationExtensions.CreateLocation(sourceText, binding),
                    bindingName ?? "<unknown>",
                    passId,
                    parameterFormat,
                    sourceFormat
                ));
            }
        }
    }

    private static void CheckPassDefinition(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XElement pass,
        string? pipelineDirectory)
    {
        var definitionAttr = pass.Attribute("Definition");
        if (definitionAttr is null) return;

        // Only .pass.xml files are collected as pass definitions by the generator.
        if (!definitionAttr.Value.EndsWith(".pass.xml", StringComparison.OrdinalIgnoreCase))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[InvalidDefinitionPath],
                LocationExtensions.CreateLocation(sourceText, definitionAttr),
                definitionAttr.Value
            ));
            return;
        }

        var resolvedPath = ResolvePath(definitionAttr.Value, pipelineDirectory);
        if (resolvedPath is null || !File.Exists(resolvedPath))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[DefinitionFileNotFound],
                LocationExtensions.CreateLocation(sourceText, definitionAttr),
                definitionAttr.Value,
                pass.Attribute("Id")?.Value ?? "<unknown>"
            ));
        }
    }

    private static void CheckResourceBinding(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XElement binding)
    {
        bool hasResource = binding.Attribute("Resource") is not null;
        bool hasSourcePass = binding.Attribute("SourcePass") is not null;
        bool hasOutput = binding.Attribute("Output") is not null;

        // Exactly one of: direct resource, or pass output.
        bool direct = hasResource && !hasSourcePass && !hasOutput;
        bool fromPass = !hasResource && hasSourcePass && hasOutput;

        if (!direct && !fromPass)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[InvalidBindingSource],
                LocationExtensions.CreateLocation(sourceText, binding),
                binding.Attribute("Name")?.Value ?? "<unknown>"
            ));
        }
    }

    // ---------------------------------------------------------------
    // Dependency graph checks
    // ---------------------------------------------------------------

    private static void CheckPassDependencyCycle(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        IEnumerable<XElement> passElements)
    {
        var passes = passElements.ToList();
        var passIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var pass in passes)
        {
            var id = pass.Attribute("Id")?.Value;
            if (id is not null) passIds.Add(id);
        }

        // Edges are stored as prerequisite -> dependent, matching execution order.
        var outgoing = passIds.ToDictionary(
            id => id,
            _ => new List<(string Target, XElement Declaration)>(),
            StringComparer.Ordinal);

        foreach (var pass in passes)
        {
            var id = pass.Attribute("Id")?.Value;
            if (id is null) continue;

            var dependencies = pass.GetChild("RenderPass.Dependencies");
            if (dependencies is not null)
            {
                foreach (var dependency in dependencies.GetChildren("PassDependency"))
                {
                    var prerequisite = dependency.Attribute("Pass")?.Value;
                    if (prerequisite is null || !passIds.Contains(prerequisite)) continue;

                    outgoing[prerequisite].Add((id, dependency));
                }
            }

            var bindings = pass.GetChild("RenderPass.Bindings");
            if (bindings is not null)
            {
                foreach (var binding in bindings.GetChildren("ResourceBinding"))
                {
                    var prerequisite = binding.Attribute("SourcePass")?.Value;
                    if (prerequisite is null || !passIds.Contains(prerequisite)) continue;

                    outgoing[prerequisite].Add((id, binding));
                }
            }
        }

        var states = passIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var path = new List<string>();

        foreach (var id in passIds.OrderBy(id => id, StringComparer.Ordinal))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (states[id] == 0 && Visit(id)) return;
        }

        bool Visit(string id)
        {
            states[id] = 1;
            path.Add(id);

            foreach (var (target, declaration) in outgoing[id].OrderBy(e => e.Target, StringComparer.Ordinal))
            {
                if (states[target] == 1)
                {
                    var cycle = path.Skip(path.IndexOf(target)).Concat(new[] { target });

                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticsById[DependencyCycle],
                        LocationExtensions.CreateLocation(sourceText, declaration),
                        string.Join(" -> ", cycle)
                    ));
                    return true;
                }

                if (states[target] == 0 && Visit(target)) return true;
            }

            path.RemoveAt(path.Count - 1);
            states[id] = 2;
            return false;
        }
    }

}
