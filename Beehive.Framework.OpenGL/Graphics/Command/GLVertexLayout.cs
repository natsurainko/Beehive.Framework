namespace Beehive.Framework.OpenGL.Graphics.Command;

/// <summary>A single vertex attribute location in a <see cref="GLVertexLayout"/>.</summary>
public readonly struct GLVertexAttribute(uint location, int components, bool normalized, uint offset)
{
    public uint Location { get; } = location;

    public int Components { get; } = components;

    public bool Normalized { get; } = normalized;

    public uint Offset { get; } = offset;
}

/// <summary>
/// Describes the vertex attribute layout of a pass. The generated pass code emits the
/// offsets and stride from the C# input layout struct.
/// </summary>
public sealed class GLVertexLayout(GLVertexAttribute[] attributes, uint stride)
{
    public GLVertexAttribute[] Attributes { get; } = attributes;

    public uint Stride { get; } = stride;
}
