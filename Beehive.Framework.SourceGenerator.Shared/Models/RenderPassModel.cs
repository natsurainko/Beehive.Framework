using Beehive.Framework.SourceGenerator.Shared.Diagnostics;
using Beehive.Framework.SourceGenerator.Shared.Helpers;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public enum RenderPassType
{
    Common,
    Graphics,
    Compute
}

public class RenderPassModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
{
    public INamedTypeSymbol Class { get; set; } = null!;
    
    public RenderPassType Type { get; set; }
    
    public ImmutableDictionary<string, RenderParameterModel> Parameters { get; set; } = ImmutableDictionary<string, RenderParameterModel>.Empty;
    
    public ImmutableDictionary<string, RenderResourceModel> Resources { get; set; } = ImmutableDictionary<string, RenderResourceModel>.Empty;
    
    public ImmutableArray<RenderShaderModel> Shaders { get; set; } = ImmutableArray<RenderShaderModel>.Empty;
    
    public INamedTypeSymbol? InputLayoutClass { get; set; }

    public ImmutableArray<RenderTargetModel> Targets { get; set; } = ImmutableArray<RenderTargetModel>.Empty;
    
    public ImmutableDictionary<string, RenderOutputModel> Outputs { get; set; } = ImmutableDictionary<string, RenderOutputModel>.Empty;
    
    public abstract class RenderParameterModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Name { get; set; } = null!;

        public abstract RenderResourceType ResourceType { get; }
        
        public static RenderParameterModel? TryParse(XmlFile xmlFile, XElement element, Compilation compilation, DiagnosticsCollection diagnostics)
        {
            return element.Name.LocalName switch
            {
                "BackBuffer" => new BackBufferParameterModel(xmlFile, element) { Name = element.MustAttribute("Name") },
                "Texture2D" => new Texture2DParameterModel(xmlFile, element) { Name = element.MustAttribute("Name") },
                "ConstantBuffer" => ConstantBufferParameterModel.Parse(xmlFile, element, compilation, diagnostics),
                "StructuredBuffer" => StructuredBufferParameterModel.Parse(xmlFile, element, compilation, diagnostics),
                _ => null // Never Reach
            };
        }
    }

    public class BackBufferParameterModel(XmlFile xmlFile, XElement element) : RenderParameterModel(xmlFile, element)
    {
        public override RenderResourceType ResourceType => RenderResourceType.BackBuffer;
    }

    public class Texture2DParameterModel(XmlFile xmlFile, XElement element) : RenderParameterModel(xmlFile, element)
    {
        public override RenderResourceType ResourceType => RenderResourceType.Texture2D;
    }

    public class ConstantBufferParameterModel(XmlFile xmlFile, XElement element) : RenderParameterModel(xmlFile, element)
    {
        public override RenderResourceType ResourceType => RenderResourceType.ConstantBuffer;
        
        public INamedTypeSymbol Class { get; set; } = null!;
        
        public static ConstantBufferParameterModel Parse(XmlFile xmlFile, XElement element, Compilation compilation, DiagnosticsCollection diagnostics)
        {
            return new ConstantBufferParameterModel(xmlFile, element)
            {
                Name = element.MustAttribute("Name"),
                Class = element.MustAttribute("Class", compilation.GetTypeByMetadataName)
                    .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                        element.Attribute("Class"), 
                        element.MustAttribute("Class")))!
            };
        }
    }
    
    public class StructuredBufferParameterModel(XmlFile xmlFile, XElement element) : RenderParameterModel(xmlFile, element)
    {
        public override RenderResourceType ResourceType => RenderResourceType.StructuredBuffer;
        
        public INamedTypeSymbol Class { get; set; } = null!;
        
        public static StructuredBufferParameterModel Parse(XmlFile xmlFile, XElement element, Compilation compilation, DiagnosticsCollection diagnostics)
        {
            return new StructuredBufferParameterModel(xmlFile, element)
            {
                Name = element.MustAttribute("Name"),
                Class = element.MustAttribute("Class", compilation.GetTypeByMetadataName)
                    .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                        element.Attribute("Class"), 
                        element.MustAttribute("Class")))!
            };
        }
    }
    
    public class RenderOutputModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Name { get; set; } = null!;

        public string Resource { get; set; } = null!;

        public RenderResourceType ResourceType { get; set; }

        public static RenderOutputModel Parse(XmlFile xmlFile, XElement element) => new(xmlFile, element)
        {
            Name = element.MustAttribute("Name"),
            Resource = element.MustAttribute("Resource"),
            ResourceType = (RenderResourceType)Enum.Parse(typeof(RenderResourceType), element.Name.LocalName)
        };
    }
    
    public abstract class RenderTargetModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Resource { get; set; } = null!;

        public static RenderTargetModel? TryParse(XmlFile xmlFile, XElement element)
        {
            return element.Name.LocalName switch
            {
                "ColorTarget" => ColorTargetModel.Parse(xmlFile, element),
                "DepthStencilTarget" => DepthStencilTargetModel.Parse(xmlFile, element),
                _ => null // Never Reach
            };
        }
    }
    
    public class ColorTargetModel(XmlFile xmlFile, XElement element) : RenderTargetModel(xmlFile, element)
    {
        public float[]? ClearColor { get; set; }

        public static ColorTargetModel Parse(XmlFile xmlFile, XElement element)
        {
            ColorTargetModel model = new(xmlFile, element) { Resource = element.MustAttribute("Resource") };
            element.IfAttribute("ClearColor")
                .Cast(a => a.Value
                    .Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(XmlConvert.ToSingle)
                    .ToArray())
                .ResultTo(r => model.ClearColor = r);
            return model;
        }
    }
    
    public class DepthStencilTargetModel(XmlFile xmlFile, XElement element) : RenderTargetModel(xmlFile, element)
    {
        public float? ClearDepth { get; set; }
        
        public uint? ClearStencil { get; set; }

        public static DepthStencilTargetModel Parse(XmlFile xmlFile, XElement element)
        {
            DepthStencilTargetModel model = new(xmlFile, element) { Resource = element.MustAttribute("Resource") };
            element.IfAttribute("ClearDepth")
                .Cast(a => XmlConvert.ToSingle(a.Value.Trim()))
                .ResultTo(r => model.ClearDepth = r);
            element.IfAttribute("ClearStencil")
                .Cast(a => XmlConvert.ToUInt32(a.Value.Trim()))
                .ResultTo(r => model.ClearStencil = r);
            return model;
        }
    }
    
    public static bool TryParse(XmlFile xmlFile, Compilation compilation, SourceProductionContext? context,
        out RenderPassModel? result)
    {
        result = null;
        if (!xmlFile.ValidateSchema(context)) return false;
        
        var rootElement = xmlFile.Document!.Root!;
        var ns = rootElement.Name.Namespace;
        
        DiagnosticsCollection diagnostics = new();
        RenderPassModel model = new(xmlFile, rootElement);
        
        if (rootElement.Name.LocalName != "RenderPass")
        {
            diagnostics.ReportAt(XmlDiagnostics.UnexpectedRoot, model, "RenderPass", rootElement.Name.LocalName);
            return diagnostics.Diagnose(context);
        }
        
        model.Class = rootElement.MustAttribute("Class", compilation.GetTypeByMetadataName)
            .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                rootElement.Attribute("Class"), 
                rootElement.MustAttribute("Class")))!;
        
        rootElement.IfAttribute("Type", () => model.Type = RenderPassType.Common)
            .Cast(a => (RenderPassType)Enum.Parse(typeof(RenderPassType), a.Value, true))
            .ResultTo(t => model.Type = t);
        
        rootElement.IfElement(ns.Key("RenderPass.Parameters"))
            .Elements()
            .Select(e => RenderParameterModel.TryParse(xmlFile, e, compilation, diagnostics))
            .OfType<RenderParameterModel>()
            .ResultTo(r => model.Parameters = r
                .ToImmutableDictionary(k => k.Name, v => v));

        rootElement.IfElement(ns.Key("RenderPass.Resources"))
            .Elements()
            .Select(e => RenderResourceModel.TryParse(xmlFile, e, compilation, diagnostics))
            .OfType<RenderResourceModel>()
            .ResultTo(r => model.Resources = r
                .ToImmutableDictionary(k => k.Id, v => v));

        rootElement.IfElement(ns.Key("RenderPass.InputLayout"))
            .Cast(e => e.MustAttribute("Class", compilation.GetTypeByMetadataName)
                .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                    e.Attribute("Class"), 
                    e.MustAttribute("Class")))!)
            .ResultTo(t => model.InputLayoutClass = t);
        
        rootElement.IfElement(ns.Key("RenderPass.Shaders"))
            .Elements()
            .Select(e => RenderShaderModel.TryParse(xmlFile, e))
            .OfType<RenderShaderModel>()
            .ResultTo(r => model.Shaders = [..r]);
        
        rootElement.IfElement(ns.Key("RenderPass.Targets"))
            .Elements()
            .Select(e => RenderTargetModel.TryParse(xmlFile, e))
            .OfType<RenderTargetModel>()
            .ResultTo(r => model.Targets = [..r]);
        
        rootElement.IfElement(ns.Key("RenderPass.Outputs"))
            .Elements()
            .Select(e => RenderOutputModel.Parse(xmlFile, e))
            .ResultTo(r => model.Outputs = r
                .ToImmutableDictionary(k => k.Name, v => v));
        
        result = model;
        return diagnostics.Diagnose(context);
    }
}
