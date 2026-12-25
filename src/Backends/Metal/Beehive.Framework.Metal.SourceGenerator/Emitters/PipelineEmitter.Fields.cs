using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PipelineEmitter
{
    private static IEnumerable<IGenerationNode> Fields(PipelineEmitterContext context)
    {
        string userPipelineType = context.Class.GetQualifiedName();
        yield return FieldExpressionNode("_userPipeline", userPipelineType,
            $"ActivatorUtilities.CreateInstance<{userPipelineType}>(serviceProvider)", "private", "readonly");

        foreach (var resource in context.Model.Resources.Items)
        {
            var reference = ResourceReference.FromResource(resource);
            yield return FieldExpressionNode(resource.Id.ToFieldName(), reference.TypeName(), "null!", "private");
        }

        foreach (var node in context.SortedNodes)
        {
            var definition = context.Definitions[node.Id];
            string type = $"{definition.Class.GetQualifiedTypeName()}.Metal";
            yield return FieldExpressionNode(PassField(node.Id), type,
                $"ActivatorUtilities.CreateInstance<{type}>(serviceProvider)", "private", "readonly");

            var textures = definition.Resources.Items.OfType<TextureResourceModel>();
            var entries = textures.Select(texture => $"[\"{texture.Id}\"] = " +
                ResourceEmitter.Usage(context.Graph.PassResourceUsages[node.Id][texture.Id])).ToArray();
            string initializer = entries.Length == 0
                ? "new Dictionary<string, MTLTextureUsage>(StringComparer.Ordinal)"
                : $"new Dictionary<string, MTLTextureUsage>(StringComparer.Ordinal) {{ {string.Join(", ", entries)} }}";
            yield return FieldExpressionNode(PassTextureUsagesField(node.Id), "IReadOnlyDictionary<string, MTLTextureUsage>",
                initializer, "private", "static", "readonly");
        }
    }
}
