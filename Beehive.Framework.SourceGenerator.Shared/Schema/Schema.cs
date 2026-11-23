using System.Xml;
using System.Xml.Schema;

namespace Beehive.Framework.SourceGenerator.Shared.Schema;

public static class Schema
{
    private static readonly Lazy<XmlSchemaSet> xmlSchema = new(LoadXmlSchema);
    private const string XmlSchemaNameSpace = "https://natsurainko.github.io/beehive.framework/rendering/schema";
    private const string XmlSchemaResourceName = "Beehive.Framework.SourceGenerator.Shared.schema.xsd";

    public static XmlSchemaSet XmlSchema => xmlSchema.Value;

    private static XmlSchemaSet LoadXmlSchema()
    {
        using var stream = typeof(Schema).Assembly.GetManifestResourceStream(XmlSchemaResourceName) ?? throw new InvalidOperationException();
        using var reader = XmlReader.Create(stream);

        XmlSchemaSet schema = new();
        schema.Add(null, reader);
        schema.Compile();
        return schema;
    }
}
