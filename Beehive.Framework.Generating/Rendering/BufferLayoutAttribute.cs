namespace Beehive.Framework.Generating.Rendering;

[AttributeUsage(AttributeTargets.Property)]
public sealed class BufferArrayLengthAttribute(int length) : Attribute
{
    public int Length { get; } = length;
}

[AttributeUsage(AttributeTargets.Class)]
public class BufferLayoutAttribute : Attribute;
