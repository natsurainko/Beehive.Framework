using Beehive.Framework.Direct3D12.SourceGenerator.Helpers;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Models;

public enum RenderPassType
{
    Common,
    Graphics,
    Compute
}

public class RenderPassModel
{
    public INamedTypeSymbol Class { get; set; }
    
    public RenderPassType Type { get; set; }
    
    public static bool TryParse(XmlFile xmlFile, Compilation compilation, SourceProductionContext? context,
        out RenderPassModel? result)
    {
        if (!xmlFile.ValidateSchema(context))
        {
            result = null;
            return false;
        }
        
        var rootElement = xmlFile.Document!.Root!;
        var ns = rootElement.Name.Namespace;
        
        DiagnosticsCollection diagnostics = new();
        RenderPassModel model = new();
        
        if (rootElement.Name.LocalName != "RenderPass")
        {
            // TODO: Report
            // diagnostics.Report();
            
            result = null;
            return false;
        }
        
        model.Class = rootElement.MustAttribute("Class", compilation.GetTypeByMetadataName)
            .WhenNull(() => { /* TODO: Report*/ })!;
        
        rootElement.IfAttribute("Type", () => model.Type = RenderPassType.Common)
            .Cast(a => (RenderPassType)Enum.Parse(typeof(RenderPassType), a.Value, true))
            .ResultTo(t => model.Type = t);
        
        result = model;
        return diagnostics.Diagnose(context);
    }
}
