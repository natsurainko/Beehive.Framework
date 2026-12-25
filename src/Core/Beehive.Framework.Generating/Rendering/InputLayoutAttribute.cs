namespace Beehive.Framework.Generating.Rendering;

public enum InputSemantics
{
    Binormal,
    Color,
    Normal,
    Position,
    Tangent,
    TexCoord,
}

[AttributeUsage(AttributeTargets.Field)]
public class InputSemanticsAttribute(InputSemantics semantics) : Attribute
{
    public InputSemantics Semantics { get; } = semantics;
}

[AttributeUsage(AttributeTargets.Struct)]
public class InputLayoutAttribute : Attribute;
