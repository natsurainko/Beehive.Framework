using Beehive.Framework.SourceGenerator.Shared.Diagnostics;
using Beehive.Framework.SourceGenerator.Shared.Helpers;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public enum RenderResourceType
{
    BackBuffer,
    Texture2D,
    ConstantBuffer,
    StructuredBuffer,
}

public enum TextureFormat
{
    R8G8B8A8_UNorm,
    R16G16B16A16_Float,
    R32G32B32A32_Float,
    R8_UNorm,
    R16_Float,
    R32_Float,
    D32_Float,
    D24_UNorm_S8_UInt
}

public enum ResizeMode
{
    ResizeToFrame,
    NoResize
}

public abstract class RenderResourceModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
{
    public string Id { get; set; } = null!;

    public abstract RenderResourceType ResourceType { get; }

    // The containing document must have passed ValidateSchema first.
    public static RenderResourceModel? TryParse(XmlFile xmlFile, XElement element, Compilation compilation, DiagnosticsCollection diagnostics)
    {
        string id = element.MustAttribute("Id");
        return element.Name.LocalName switch
        {
            "BackBuffer" => new BackBufferModel(xmlFile, element) { Id = id },
            "Texture2D" => Texture2DModel.Parse(xmlFile, element, diagnostics),
            "ConstantBuffer" => ConstantBufferModel.Parse(xmlFile, element, compilation, diagnostics),
            "StructuredBuffer" => StructuredBufferModel.Parse(xmlFile, element, compilation, diagnostics),
            _ => null // Never Reach
        };
    }
}

public class BackBufferModel(XmlFile xmlFile, XElement element) : RenderResourceModel(xmlFile, element)
{
    public override RenderResourceType ResourceType => RenderResourceType.BackBuffer;
}

public class Texture2DModel(XmlFile xmlFile, XElement element) : RenderResourceModel(xmlFile, element)
{
    public override RenderResourceType ResourceType => RenderResourceType.Texture2D;

    public TextureFormat Format { get; set; }

    public ResizeMode ResizeMode { get; set; } = ResizeMode.ResizeToFrame;

    public uint? Width { get; set; }

    public uint? Height { get; set; }

    public float[]? OptimizeClearColor { get; set; }

    public float? OptimizeClearDepth { get; set; }

    public uint? OptimizeClearStencil { get; set; }

    public static Texture2DModel Parse(XmlFile xmlFile, XElement element, DiagnosticsCollection diagnostics)
    {
        Texture2DModel model = new(xmlFile, element)
        {
            Id = element.MustAttribute("Id"),
            Format = element.MustAttribute("Format", value => (TextureFormat)Enum.Parse(typeof(TextureFormat), value))
        };

        element.IfAttribute("ResizeMode")
            .Cast(a => (ResizeMode)Enum.Parse(typeof(ResizeMode), a.Value.Trim()))
            .ResultTo(r => model.ResizeMode = r);
        element.IfAttribute("Width")
            .Cast(a => XmlConvert.ToUInt32(a.Value.Trim()))
            .ResultTo(r => model.Width = r);
        element.IfAttribute("Height")
            .Cast(a => XmlConvert.ToUInt32(a.Value.Trim()))
            .ResultTo(r => model.Height = r);
        element.IfAttribute("OptimizeClearColor")
            .Cast(a => a.Value.Split(' ').Select(float.Parse).ToArray())
            .ResultTo(r => model.OptimizeClearColor = r);
        element.IfAttribute("OptimizeClearDepth")
            .Cast(a => XmlConvert.ToSingle(a.Value.Trim()))
            .ResultTo(r => model.OptimizeClearDepth = r);
        element.IfAttribute("OptimizeClearStencil")
            .Cast(a => XmlConvert.ToUInt32(a.Value.Trim()))
            .ResultTo(r => model.OptimizeClearStencil = r);

        if (model.ResizeMode == ResizeMode.NoResize &&
            (element.Attribute("Width") == null || element.Attribute("Height") == null))
            diagnostics.ReportAt(ResourceDiagnostics.MissingFixedSize, model, model.Id);

        return model;
    }
}

public class ConstantBufferModel(XmlFile xmlFile, XElement element) : RenderResourceModel(xmlFile, element)
{
    public override RenderResourceType ResourceType => RenderResourceType.ConstantBuffer;
    
    public INamedTypeSymbol Class { get; set; } = null!;

    public static ConstantBufferModel Parse(XmlFile xmlFile, XElement element, Compilation compilation, DiagnosticsCollection diagnostics)
    {
        return new ConstantBufferModel(xmlFile, element)
        {
            Id = element.MustAttribute("Id"),
            Class = element.MustAttribute("Class", compilation.GetTypeByMetadataName)
                .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                    element.Attribute("Class"), 
                    element.MustAttribute("Class")))!
        };
    }
}

public class StructuredBufferModel(XmlFile xmlFile, XElement element) : RenderResourceModel(xmlFile, element)
{
    public override RenderResourceType ResourceType => RenderResourceType.StructuredBuffer;

    public uint Count { get; set; }

    public INamedTypeSymbol Class { get; set; } = null!;
    
    public static StructuredBufferModel Parse(XmlFile xmlFile, XElement element, Compilation compilation, DiagnosticsCollection diagnostics)
    {
        return new StructuredBufferModel(xmlFile, element)
        {
            Id = element.MustAttribute("Id"),
            Count = element.MustAttribute("Count", value => XmlConvert.ToUInt32(value.Trim())),
            Class = element.MustAttribute("Class", compilation.GetTypeByMetadataName)
                .WhenNull(() => diagnostics.ReportAt(ModelDiagnostics.ClassNotFound, xmlFile,
                    element.Attribute("Class"), 
                    element.MustAttribute("Class")))!
        };
    }
}
