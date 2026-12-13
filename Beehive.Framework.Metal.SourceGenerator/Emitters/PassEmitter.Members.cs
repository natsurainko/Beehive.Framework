using Beehive.Framework.SourceGenerator.Shared.Graph;
using Nrk.SourceGenerator.Common.Extensions;
using Nrk.SourceGenerator.Common.Node;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static partial class PassEmitter
{
    private static IEnumerable<IGenerationNode> Fields(PassEmitterContext context)
    {
        yield return FieldNode("_metalPass", "MetalPass?", "private");

        foreach (var resource in context.Model.Resources.Items)
        {
            var reference = context.References[resource.Id];
            yield return FieldExpressionNode(resource.Id.ToFieldName(), reference.TypeName(), "null!", "private");
        }
    }

    private static IEnumerable<IGenerationNode> Properties(PassEmitterContext context)
    {
        foreach (var reference in context.References.Values.Where(reference => reference.IsParameter))
        {
            string name = reference.Name;
            string type = reference.TypeName();
            if (reference.Kind is ResourceKind.ConstantBuffer or ResourceKind.StructuredBuffer)
            {
                yield return PropertyWithAccessorsExpressionNode(name, type, "null!",
                    setter: $"set {{ field = value; base.{name} = value; }}", keywords: ["public", "new"]);
            }
            else
            {
                yield return PropertyWithAccessorsExpressionNode(name, type, "null!", keywords: ["public"]);
            }
        }

        foreach (var output in context.Model.Outputs.Items)
        {
            var reference = context.References[output.Resource];
            if (reference.IsParameter && output.Name == reference.Name) continue;

            yield return PropertyExpressionNode(output.Name, reference.TypeName(), reference.Identifier(), "public");
        }
    }
}
