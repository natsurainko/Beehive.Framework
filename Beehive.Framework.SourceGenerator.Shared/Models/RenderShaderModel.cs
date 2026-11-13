using Beehive.Framework.SourceGenerator.Shared.Helpers;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public enum RenderShaderType
{
    Vertex,
    Pixel,
    Compute
}

public enum UavAccess
{
    Read,
    Write,
    ReadWrite
}

public class RenderShaderModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
{
    public RenderShaderType Type { get; set; }

    public string Source { get; set; } = null!;

    public string EntryPoint { get; set; } = null!;

    public ImmutableDictionary<string, ShaderBindingModel> Bindings { get; set; } = ImmutableDictionary<string, ShaderBindingModel>.Empty;

    public abstract class ShaderBindingModel(XmlFile xmlFile, XElement element) : BaseXmlModel(xmlFile, element)
    {
        public string Name { get; set; } = null!;

        public string Resource { get; set; } = null!;

        public static ShaderBindingModel? TryParse(XmlFile xmlFile, XElement element)
        {
            ShaderBindingModel? model = element.Name.LocalName switch
            {
                "ShaderResourceBinding" => new ShaderResourceBindingModel(xmlFile, element),
                "ConstantBufferBinding" => new ConstantBufferBindingModel(xmlFile, element),
                "UnorderedAccessBinding" => new UnorderedAccessBindingModel(xmlFile, element),
                _ => null
            };
            if (model == null) return null;

            model.Name = element.MustAttribute("Name");
            model.Resource = element.MustAttribute("Resource");

            if (model is UnorderedAccessBindingModel unorderedAccess)
                element.IfAttribute("Access")
                    .Cast(a => (UavAccess)Enum.Parse(typeof(UavAccess), a.Value.Trim()))
                    .ResultTo(r => unorderedAccess.Access = r);

            return model;
        }
    }

    public class ShaderResourceBindingModel(XmlFile xmlFile, XElement element) : ShaderBindingModel(xmlFile, element);

    public class ConstantBufferBindingModel(XmlFile xmlFile, XElement element) : ShaderBindingModel(xmlFile, element);

    public class UnorderedAccessBindingModel(XmlFile xmlFile, XElement element) : ShaderBindingModel(xmlFile, element)
    {
        public UavAccess Access { get; set; } = UavAccess.ReadWrite;
    }

    public static RenderShaderModel? TryParse(XmlFile xmlFile, XElement element)
    {
        RenderShaderType? type = element.Name.LocalName switch
        {
            "VertexShader" => RenderShaderType.Vertex,
            "PixelShader" => RenderShaderType.Pixel,
            "ComputeShader" => RenderShaderType.Compute,
            _ => null // Never Reach
        };
        if (type == null) return null;

        RenderShaderModel model = new(xmlFile, element)
        {
            Type = type.Value,
            Source = element.MustAttribute("Source"),
            EntryPoint = element.MustAttribute("EntryPoint")
        };

        element.IfElement(element.Name.Namespace.Key($"{element.Name.LocalName}.Bindings"))
            .Elements()
            .Select(e => ShaderBindingModel.TryParse(xmlFile, e))
            .OfType<ShaderBindingModel>()
            .ResultTo(r => model.Bindings = r
                .ToImmutableDictionary(k => k.Name, v => v));

        return model;
    }
}
