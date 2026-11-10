using System.Collections.Immutable;
using System.IO;
using System.Xml.Linq;
using Beehive.Framework.Direct3D12.SourceGenerator.Helpers;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Models;

public class RenderPipelineModel
{
    public INamedTypeSymbol Class { get; set; }

    public ImmutableDictionary<string, RenderPassReferenceModel> Passes { get; set; }
    
    public class RenderPassReferenceModel
    {
        public string Id { get; set; }
        
        public RenderPassModel Definition { get; set; }

        public static RenderPassReferenceModel? TryParse(XElement passElement, string baseDirectory,
            ImmutableDictionary<string, XmlFile> passes,
            Compilation compilation, DiagnosticsCollection diagnostics)
        {
            var definitionPath = PathHelper.ResolvePath(baseDirectory, passElement.Attribute("Definition")!.Value);
            if (!passes.TryGetValue(definitionPath, out var xmlFile))
            {
                // TODO: Report
                return null;
            }

            // Prevent redundant error reporting by handling cases where `SourceProductionContext` is null.
            if (!RenderPassModel.TryParse(xmlFile, compilation, null, out var result))
            {
                // TODO: Report
                return null;
            }
            
            return new RenderPassReferenceModel
            {
                Id = passElement.Attribute("Id")!.Value,
                Definition = result!
            };
        }
    }

    public static bool TryParse(XmlFile xmlFile, ImmutableArray<XmlFile> passFiles, Compilation compilation,
        SourceProductionContext? context, out RenderPipelineModel? result)
    {
        if (!xmlFile.ValidateSchema(context))
        {
            result = null;
            return false;
        }
        
        var rootElement = xmlFile.Document!.Root!;
        var ns = rootElement.Name.Namespace;
        
        DiagnosticsCollection diagnostics = new();
        RenderPipelineModel model = new();
        
        if (rootElement.Name.LocalName != "RenderPipeline")
        {
            // TODO: Report
            // diagnostics.Report();
            
            result = null;
            return false;
        }

        model.Class = rootElement.MustAttribute("Class", compilation.GetTypeByMetadataName)
            .WhenNull(() => { /* TODO: Report*/ })!;

        var baseDirectory = Path.GetDirectoryName(PathHelper.GetFullPath(xmlFile.Path))!;
        var passDictionary = passFiles.ToImmutableDictionary(
            file => PathHelper.GetFullPath(file.Path),
            file => file,
            PathHelper.Comparer);
        
        rootElement.IfElement(ns.Key("RenderPipeline.Passes"))
            .Cast(e => e.Elements())
            .Select(e => RenderPassReferenceModel.TryParse(e, baseDirectory, passDictionary, compilation, diagnostics))
            .OfType<RenderPassReferenceModel>()
            .ResultTo(e => model.Passes = e
                .ToImmutableDictionary(kvp => kvp.Id, kvp => kvp));
        
        result = model;
        return diagnostics.Diagnose(context);
    }
}
