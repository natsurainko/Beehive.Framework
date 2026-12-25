using System.Xml.Linq;
using System.Xml.Serialization;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Schema;

// Deserializes Schema models from an already parsed XML document.
// Structural correctness is guaranteed by the Common analyzers; parsing
// failures are still caught and reported through the TryParse result.
public static class SchemaParser
{
    private static readonly XmlSerializer RenderPassSerializer = new(typeof(RenderPassModel));
    private static readonly XmlSerializer RenderPipelineSerializer = new(typeof(RenderPipelineModel));

    public static bool TryParse(XDocument document, out RenderPassModel? model)
    {
        try
        {
            using var reader = document.CreateReader();
            model = (RenderPassModel?)RenderPassSerializer.Deserialize(reader);
            return model is not null;
        }
        catch
        {
            model = null;
            return false;
        }
    }

    public static bool TryParse(XDocument document, out RenderPipelineModel? model)
    {
        try
        {
            using var reader = document.CreateReader();
            model = (RenderPipelineModel?)RenderPipelineSerializer.Deserialize(reader);
            return model is not null;
        }
        catch
        {
            model = null;
            return false;
        }
    }
}
