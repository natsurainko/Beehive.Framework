using System.Xml.Schema;

namespace Beehive.Framework.SourceGenerator.Common;

public static class Constants
{
    private const string XmlSchemaNameSpace = "https://natsurainko.github.io/beehive.framework/rendering/schema";
    
    public static XmlSchemaSet XmlSchema { get; }
    
    public const string RenderPipelineQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.RenderPipelineAttribute";
    public const string RenderPassQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.RenderPassAttribute";

    static Constants()
    {
        using var stream = typeof(Constants).Assembly.GetManifestResourceStream(
            "Beehive.Framework.SourceGenerator.Common.schema.xsd") ?? throw new InvalidOperationException();
        using var reader = XmlReader.Create(stream);

        XmlSchema = new XmlSchemaSet();
        XmlSchema.Add(null, reader);
        XmlSchema.Compile();
    }
}
