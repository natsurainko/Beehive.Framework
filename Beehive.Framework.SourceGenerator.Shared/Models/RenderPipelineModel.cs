using System.IO;
using Beehive.Framework.SourceGenerator.Shared.Diagnostics;
using Beehive.Framework.SourceGenerator.Shared.Helpers;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public class RenderPipelineModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
{
    public INamedTypeSymbol Class { get; set; } = null!;

    public ImmutableDictionary<string, RenderPassReferenceModel> Passes { get; set; } = ImmutableDictionary<string, RenderPassReferenceModel>.Empty;
    
    public ImmutableDictionary<string, RenderResourceModel> Resources { get; set; } = ImmutableDictionary<string, RenderResourceModel>.Empty;
    
    public PresentReferenceModel? Present { get; set; }
    
    public class ResourceBindingModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Name { get; set; } = null!;

        public string? Resource { get; set; }

        public string? SourcePass { get; set; }

        public string? Output { get; set; }

        public static ResourceBindingModel Parse(XmlFile xmlFile, XElement element, DiagnosticsCollection diagnostics)
        {
            ResourceBindingModel model = new(xmlFile, element) { Name = element.MustAttribute("Name") };
            element.IfAttribute("Resource")
                .ResultTo(a => model.Resource = a.Value.Trim());
            element.IfAttribute("SourcePass")
                .ResultTo(a => model.SourcePass = a.Value.Trim());
            element.IfAttribute("Output")
                .ResultTo(a => model.Output = a.Value.Trim());

            bool direct = model.Resource != null && model.SourcePass == null && model.Output == null;
            bool output = model.Resource == null && model.SourcePass != null && model.Output != null;
            
            if (!direct && !output)
                diagnostics.ReportAt(RenderPipelineDiagnostics.InvalidBindingSource, model, model.Name);

            return model;
        }
    }

    public class PassDependencyModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Pass { get; set; } = null!;

        public static PassDependencyModel Parse(XmlFile xmlFile, XElement element) => new(xmlFile, element) { Pass = element.MustAttribute("Pass") };
    }
    
    public class RenderPassReferenceModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Id { get; set; } = null!;
        
        public RenderPassModel Definition { get; set; } = null!;

        public ImmutableDictionary<string, ResourceBindingModel> Bindings { get; set; } = ImmutableDictionary<string, ResourceBindingModel>.Empty;

        public ImmutableArray<PassDependencyModel> Dependencies { get; set; } = ImmutableArray<PassDependencyModel>.Empty;
        
        public static RenderPassReferenceModel? TryParse(XmlFile xmlFile, XElement passElement, string baseDirectory,
            ImmutableDictionary<string, XmlFile> passes,
            Compilation compilation, DiagnosticsCollection diagnostics)
        {
            var definitionPath = PathHelper.ResolvePath(baseDirectory, passElement.MustAttribute("Definition"));
            if (!passes.TryGetValue(definitionPath, out var definitionFile))
            {
                diagnostics.ReportAt(RenderPipelineDiagnostics.DefinitionNotFound, xmlFile,
                    passElement.Attribute("Definition"), definitionPath);
                
                return null;
            }

            // Pass definitions are validated separately by the generator.
            // Report a summary here to avoid repeating their diagnostics for every instance.
            if (!RenderPassModel.TryParse(definitionFile, compilation, null, out var result))
            {
                diagnostics.ReportAt(RenderPipelineDiagnostics.InvalidDefinition, xmlFile,
                    passElement.Attribute("Definition"), definitionPath);
                
                return null;
            }
            
            var ns = passElement.Name.Namespace;
            
            RenderPassReferenceModel model = new(xmlFile, passElement)
            {
                Id = passElement.MustAttribute("Id"),
                Definition = result!
            };
            
            passElement.IfElement(ns.Key("RenderPass.Bindings"))
                .Elements()
                .Select(e => ResourceBindingModel.Parse(xmlFile, e, diagnostics))
                .ResultTo(r => model.Bindings = r.ToImmutableDictionary(k => k.Name, v => v));

            passElement.IfElement(ns.Key("RenderPass.Dependencies"))
                .Elements()
                .Select(e => PassDependencyModel.Parse(xmlFile, e))
                .ResultTo(r => model.Dependencies = [..r]);
            
            return model;
        }
    }
    
    public class PresentReferenceModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public RenderResourceModel Resource { get; set; } = null!;

        public static PresentReferenceModel Parse(XElement element, RenderPipelineModel pipelineModel)
            => new(pipelineModel.XmlFile, element) { Resource = pipelineModel.Resources[element.MustAttribute("Resource")] };
    }

    public static bool TryParse(XmlFile xmlFile, ImmutableArray<XmlFile> passFiles, Compilation compilation,
        SourceProductionContext? context, out RenderPipelineModel? result)
    {
        result = null;
        if (!xmlFile.ValidateSchema(context)) return false;
        
        var rootElement = xmlFile.Document!.Root!;
        var ns = rootElement.Name.Namespace;
        
        DiagnosticsCollection diagnostics = new();
        RenderPipelineModel model = new(xmlFile, rootElement);
        
        if (rootElement.Name.LocalName != "RenderPipeline")
        {
            diagnostics.ReportAt(XmlDiagnostics.UnexpectedRoot, model, "RenderPipeline", rootElement.Name.LocalName);
            return diagnostics.Diagnose(context);
        }

        model.Class = rootElement.MustAttribute("Class", compilation.GetTypeByMetadataName)
            .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                rootElement.Attribute("Class"), 
                rootElement.MustAttribute("Class")))!;

        var baseDirectory = Path.GetDirectoryName(PathHelper.GetFullPath(xmlFile.Path))!;
        var passDictionary = passFiles.ToImmutableDictionary(
            file => PathHelper.GetFullPath(file.Path),
            file => file,
            PathHelper.Comparer);
        
        rootElement.IfElement(ns.Key("RenderPipeline.Passes"))
            .Elements()
            .Select(e => RenderPassReferenceModel.TryParse(xmlFile, e, baseDirectory, passDictionary, compilation, diagnostics))
            .OfType<RenderPassReferenceModel>()
            .ResultTo(e => model.Passes = e
                .ToImmutableDictionary(kvp => kvp.Id, kvp => kvp));

        model.Resources = rootElement.MustElement(ns.Key("RenderPipeline.Resources"))
            .Elements()
            .Select(e => RenderResourceModel.TryParse(xmlFile, e, compilation, diagnostics))
            .OfType<RenderResourceModel>()
            .ToImmutableDictionary(kvp => kvp.Id, kvp => kvp);
        
        rootElement.IfElement(ns.Key("RenderPipeline.Present"))
            .Cast(e => PresentReferenceModel.Parse(e, model))
            .ResultTo(p => model.Present = p);
        
        result = model;
        return diagnostics.Diagnose(context);
    }
}
