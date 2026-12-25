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

// This analyzer intentionally checks referenced shader files on disk.
#pragma warning disable RS1035

namespace Beehive.Framework.Common.SourceGenerator.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public partial class RenderPassXmlAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => AllDiagnostics;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // Perform an independent analysis for each pass.xml
        context.RegisterAdditionalFileAction(AnalyzeFile);
    }

    private void AnalyzeFile(AdditionalFileAnalysisContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();

        // Skip non-pass.xml files
        if (!context.AdditionalFile.EndsWithExtension(".pass.xml")) return;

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
            if (root is null || root.Name.LocalName != "RenderPass")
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

        #region 4. Check RenderPass.Class
        {
            var root = sourceText.Document.Root!;
            var classAttr = root.Attribute("Class");
            if (classAttr is not null)
            {
                var symbol = context.Compilation.GetTypeByMetadataName(classAttr.Value.Trim().TrimGlobalPrefix());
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
                    CheckRenderPassClass(context, sourceText, classAttr, symbol);
                }
            }
        }
        #endregion

        #region 5. Check RenderPass.Parameters
        {
            var root = sourceText.Document.Root!;
            var parameters = root.GetChild("RenderPass.Parameters");
            if (parameters is not null)
            {
                var bufferLayoutAttrType = context.Compilation.GetTypeByMetadataName(BufferLayoutAttributeName);

                foreach (var element in parameters.Elements())
                {
                    context.CancellationToken.ThrowIfCancellationRequested();

                    if (element.Name.LocalName is not ("ConstantBuffer" or "StructuredBuffer" or "RWStructuredBuffer")) continue;

                    var classAttr = element.Attribute("Class");
                    if (classAttr is null) continue;

                    var symbol = context.Compilation.GetTypeByMetadataName(
                        classAttr.Value.Trim().TrimGlobalPrefix());
                    if (symbol is null)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticsById[ClassSymbolNotFound],
                            LocationExtensions.CreateLocation(sourceText, classAttr),
                            classAttr.Value
                        ));
                        continue;
                    }

                    CheckBufferClass(context, sourceText, classAttr, symbol, bufferLayoutAttrType);
                }
            }
        }
        #endregion

        #region 5.1 Check BackBuffer Shader Bindings
        {
            var root = sourceText.Document.Root!;
            var parameters = root.GetChild("RenderPass.Parameters");
            var shaders = root.GetChild("RenderPass.Shaders");

            if (parameters is not null && shaders is not null)
            {
                HashSet<string> backBuffers = new(
                    parameters.GetChildren("BackBuffer")
                        .Select(element => element.Attribute("Name")?.Value)
                        .OfType<string>(),
                    StringComparer.Ordinal);

                if (backBuffers.Count > 0)
                {
                    foreach (var binding in shaders.Descendants().Where(element =>
                                 element.Name.LocalName is "ShaderResourceBinding" or "UnorderedAccessBinding"))
                    {
                        context.CancellationToken.ThrowIfCancellationRequested();

                        var resourceAttr = binding.Attribute("Resource");
                        if (resourceAttr is null || !backBuffers.Contains(resourceAttr.Value)) continue;

                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticsById[BackBufferShaderBindingNotSupported],
                            LocationExtensions.CreateLocation(sourceText, resourceAttr),
                            binding.Attribute("Name")?.Value ?? "<unknown>",
                            resourceAttr.Value
                        ));
                    }
                }
            }
        }
        #endregion

        #region 6. Check RenderPass.Resources
        {
            var root = sourceText.Document.Root!;
            var resources = root.GetChild("RenderPass.Resources");
            if (resources is not null)
            {
                foreach (var texture in resources.Elements().Where(element =>
                             element.Name.LocalName is "Texture2D" or "Texture2DArray"))
                {
                    context.CancellationToken.ThrowIfCancellationRequested();
                    CheckTextureResource(context, sourceText, texture);
                }
            }
        }
        #endregion

        #region 7. Check RenderPass.InputLayout
        {
            var root = sourceText.Document.Root!;
            var inputLayout = root.GetChild("RenderPass.InputLayout");
            if (inputLayout is not null)
            {
                var classAttr = inputLayout.Attribute("Class");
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
                        CheckInputLayoutClass(context, sourceText, classAttr, symbol);
                    }
                }
            }
        }
        #endregion

        #region 8. Check RenderPass.Shaders
        {
            var root = sourceText.Document.Root!;
            var shaders = root.GetChild("RenderPass.Shaders");
            if (shaders is not null)
            {
                var projectDir = GetProjectDirectory(context);

                foreach (var shader in shaders.Elements())
                {
                    context.CancellationToken.ThrowIfCancellationRequested();

                    if (shader.Name.LocalName is not ("VertexShader" or "PixelShader" or "ComputeShader")) continue;

                    var sourceAttr = shader.Attribute("Source");
                    if (sourceAttr is null) continue;

                    var resolvedPath = ResolvePath(sourceAttr.Value, projectDir);
                    if (resolvedPath is null || !File.Exists(resolvedPath))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticsById[ShaderFileNotFound],
                            LocationExtensions.CreateLocation(sourceText, sourceAttr),
                            sourceAttr.Value
                        ));
                    }
                }
            }
        }
        #endregion

        #region 9. Check RenderPass.Targets
        {
            var root = sourceText.Document.Root!;
            var targets = root.GetChild("RenderPass.Targets");
            if (targets is not null)
            {
                // Gather formats declared by local resources and texture parameters.
                var resourceFormats = new Dictionary<string, string>(StringComparer.Ordinal);

                var resources = root.GetChild("RenderPass.Resources");
                if (resources is not null)
                {
                    foreach (var texture in resources.Elements().Where(element =>
                                 element.Name.LocalName is "Texture2D" or "Texture2DArray"))
                    {
                        var id = texture.Attribute("Id")?.Value;
                        var format = texture.Attribute("Format")?.Value;
                        if (id is not null && format is not null)
                            resourceFormats[id] = format;
                    }
                }

                var parameters = root.GetChild("RenderPass.Parameters");
                if (parameters is not null)
                {
                    foreach (var texture in parameters.Elements().Where(element =>
                                 element.Name.LocalName is "Texture2D" or "Texture2DArray"))
                    {
                        var name = texture.Attribute("Name")?.Value;
                        var format = texture.Attribute("Format")?.Value;
                        if (name is not null && format is not null)
                            resourceFormats[name] = format;
                    }
                }

                foreach (var target in targets.Elements())
                {
                    context.CancellationToken.ThrowIfCancellationRequested();

                    var resourceAttr = target.Attribute("Resource");
                    if (resourceAttr is null) continue;
                    if (!resourceFormats.TryGetValue(resourceAttr.Value, out var format)) continue;

                    bool compatible = target.Name.LocalName switch
                    {
                        "ColorTarget"        => SupportsClearColor(format),
                        "DepthStencilTarget" => SupportsClearDepth(format),
                        _                    => true
                    };

                    if (!compatible)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticsById[UnsupportedTargetFormat],
                            LocationExtensions.CreateLocation(sourceText, resourceAttr),
                            target.Name.LocalName,
                            resourceAttr.Value,
                            format
                        ));
                    }
                }
            }
        }
        #endregion

        #region 10. Check RenderPass.Outputs
        {
            // Reserved for future semantic checks of RenderPass.Outputs.
        }
        #endregion
    }
}

public partial class RenderPassXmlAnalyzer
{
    // Framework type metadata names.
    private const string RenderPassAttributeName = "Beehive.Framework.Generating.Rendering.RenderPassAttribute";
    private const string BufferLayoutAttributeName = "Beehive.Framework.Generating.Rendering.BufferLayoutAttribute";
    private const string InputLayoutAttributeName = "Beehive.Framework.Generating.Rendering.InputLayoutAttribute";
    private const string IRenderPassInterfaceName = "Beehive.Framework.Rendering.IRenderPass";

    // Diagnostic IDs.
    private const string XmlParsingFailed            = "BFG0001";
    private const string XmlSchemaValidationFailed   = "BFG0002";
    private const string InvalidRootElement          = "BFG0003";
    private const string ClassSymbolNotFound         = "BFG0004";
    private const string MissingRenderPassAttribute  = "BFG0005";
    private const string NotPartialClass             = "BFG0006";
    private const string MissingRenderPassInterface  = "BFG0007";
    private const string BufferClassNotAbstract      = "BFG0008";
    private const string MissingBufferLayoutAttribute = "BFG0009";
    private const string ResizeModeWithExplicitSize  = "BFG0010";
    private const string UnsupportedClearColor       = "BFG0011";
    private const string UnsupportedClearDepth       = "BFG0012";
    private const string UnsupportedClearStencil     = "BFG0013";
    private const string ShaderFileNotFound          = "BFG0014";
    private const string UnsupportedTargetFormat     = "BFG0015";
    private const string InputLayoutClassNotStruct   = "BFG0016";
    private const string MissingInputLayoutAttribute = "BFG0017";
    private const string BackBufferShaderBindingNotSupported = "BFG0018";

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
            messageFormat: "The pass definition '{0}' must have 'RenderPass' as its root element, but found '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The .pass.xml file must use 'RenderPass' as its root element."
        ),
        new(
            id: ClassSymbolNotFound,
            title: "Class symbol not found",
            messageFormat: "Could not find type '{0}' referenced in the pass definition",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The class name specified in the XML could not be resolved to a type in the current compilation."
        ),
        new(
            id: MissingRenderPassAttribute,
            title: "Missing RenderPassAttribute",
            messageFormat: "Type '{0}' must be annotated with '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The RenderPass class must be annotated with the RenderPassAttribute."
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
            id: MissingRenderPassInterface,
            title: "Missing IRenderPass interface",
            messageFormat: "Type '{0}' must implement interface '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The RenderPass class must implement the IRenderPass interface."
        ),
        new(
            id: BufferClassNotAbstract,
            title: "Buffer class is not abstract",
            messageFormat: "Buffer layout type '{0}' must be declared as an abstract class",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Buffer parameter classes (ConstantBuffer, StructuredBuffer, RWStructuredBuffer) must be abstract."
        ),
        new(
            id: MissingBufferLayoutAttribute,
            title: "Missing BufferLayoutAttribute",
            messageFormat: "Buffer layout type '{0}' must be annotated with '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Buffer parameter classes (ConstantBuffer, StructuredBuffer, RWStructuredBuffer) must be annotated with BufferLayoutAttribute."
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
            id: ShaderFileNotFound,
            title: "Shader source file not found",
            messageFormat: "Shader source file '{0}' referenced in the pass definition was not found",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The shader Source attribute must reference a file that exists relative to the project directory."
        ),
        new(
            id: UnsupportedTargetFormat,
            title: "Render target format is incompatible",
            messageFormat: "The '{0}' target references resource '{1}' whose format '{2}' is not compatible",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "ColorTarget must reference a color format and DepthStencilTarget must reference a depth/stencil format."
        ),
        new(
            id: InputLayoutClassNotStruct,
            title: "Input layout class is not a struct",
            messageFormat: "Input layout type '{0}' must be declared as a struct",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "RenderPass.InputLayout must reference a struct whose fields describe the vertex input elements."
        ),
        new(
            id: MissingInputLayoutAttribute,
            title: "Missing InputLayoutAttribute",
            messageFormat: "Input layout type '{0}' must be annotated with '{1}'",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The struct referenced by RenderPass.InputLayout must be annotated with InputLayoutAttribute."
        ),
        new(
            id: BackBufferShaderBindingNotSupported,
            title: "Back buffer cannot be used as a shader resource",
            messageFormat: "Binding '{0}' uses back buffer parameter '{1}' as a shader resource or unordered access resource, which is not supported",
            category: "BFG",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "The back buffer is only available as a render target handle; it cannot be bound as a shader resource or unordered access resource."
        ),
    }.ToImmutableDictionary(d => d.Id, StringComparer.Ordinal);

    private static readonly ImmutableArray<DiagnosticDescriptor> AllDiagnostics = [.. DiagnosticsById.Values];
}

public partial class RenderPassXmlAnalyzer
{
    // ---------------------------------------------------------------
    // Per-element checks
    // ---------------------------------------------------------------

    private static void CheckRenderPassClass(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XAttribute classAttr,
        INamedTypeSymbol symbol)
    {
        // Must carry [RenderPass].
        var renderPassAttrType = context.Compilation.GetTypeByMetadataName(RenderPassAttributeName);
        if (renderPassAttrType is not null && !symbol.HasAttribute(renderPassAttrType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[MissingRenderPassAttribute],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name,
                RenderPassAttributeName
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

        // Must implement IRenderPass.
        var irpType = context.Compilation.GetTypeByMetadataName(IRenderPassInterfaceName);
        if (irpType is not null && !symbol.IsInterfaceImplemented(irpType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[MissingRenderPassInterface],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name,
                irpType.ToDisplayString()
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

    private static void CheckInputLayoutClass(
        AdditionalFileAnalysisContext context,
        XmlSourceText sourceText,
        XAttribute classAttr,
        INamedTypeSymbol symbol)
    {
        // Must be a struct.
        if (symbol.TypeKind != TypeKind.Struct)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[InputLayoutClassNotStruct],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name
            ));
        }

        // Must carry [InputLayout].
        var inputLayoutAttrType = context.Compilation.GetTypeByMetadataName(InputLayoutAttributeName);
        if (inputLayoutAttrType is not null && !symbol.HasAttribute(inputLayoutAttrType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticsById[MissingInputLayoutAttribute],
                LocationExtensions.CreateLocation(sourceText, classAttr),
                symbol.Name,
                InputLayoutAttributeName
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
        var resizeMode = texture.Attribute("ResizeMode")?.Value ?? "ResizeToFrame";
        if (resizeMode == "ResizeToFrame")
        {
            var width = texture.Attribute("Width");
            var height = texture.Attribute("Height");
            if (width is not null || height is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticsById[ResizeModeWithExplicitSize],
                    LocationExtensions.CreateLocation(sourceText, width ?? height!),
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
}
