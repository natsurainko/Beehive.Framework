using System.Xml.Schema;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared;

public static class Constants
{
    private static readonly Lazy<XmlSchemaSet> Schema = new(CreateXmlSchema);

    public static XmlSchemaSet XmlSchema => Schema.Value;
    
    private const string XmlSchemaNameSpace = "https://natsurainko.github.io/beehive.framework/rendering/schema";
    
    public const string RenderPipelineQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.RenderPipelineAttribute";
    public const string RenderPassQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.RenderPassAttribute";

    public const string BufferLayoutQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.BufferLayoutAttribute";
    public const string BufferArrayLengthQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.BufferArrayLengthAttribute";
    
    public static readonly (string Key, string MetadataName, FieldTypeKind Kind, int Size)[] BufferFieldValueTypes =
    [
        ("float", "System.Single", FieldTypeKind.Float, 4),
        ("float2", "System.Numerics.Vector2", FieldTypeKind.Vector2, 8),
        ("float3", "System.Numerics.Vector3", FieldTypeKind.Vector3, 12),
        ("float4", "System.Numerics.Vector4", FieldTypeKind.Vector4, 16),
        ("matrix4x4", "System.Numerics.Matrix4x4", FieldTypeKind.Matrix4x4, 64)
    ];
    
    public static ImmutableDictionary<string, INamedTypeSymbol> GetNumericsSymbols(Compilation compilation)
    {
        return BufferFieldValueTypes.ToImmutableDictionary(
            type => type.Key,
            type => compilation.GetTypeByMetadataName(type.MetadataName)!);
    }
    
    private static XmlSchemaSet CreateXmlSchema()
    {
        using var stream = typeof(Constants).Assembly.GetManifestResourceStream(
            "Beehive.Framework.SourceGenerator.Shared.schema.xsd") ?? throw new InvalidOperationException();
        using var reader = XmlReader.Create(stream);

        XmlSchemaSet schema = new();
        schema.Add(null, reader);
        schema.Compile();
        return schema;
    }
}
