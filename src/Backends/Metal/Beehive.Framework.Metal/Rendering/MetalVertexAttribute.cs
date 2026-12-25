using Metal.NET;

namespace Beehive.Framework.Metal.Rendering;

public readonly record struct MetalVertexAttribute(string Semantic, MTLVertexFormat Format, nuint Offset);
