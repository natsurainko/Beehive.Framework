namespace Beehive.Framework.Rendering.Buffers;

public interface IConstantBuffer<out T> where T : class
{
    T Value { get; }
}
