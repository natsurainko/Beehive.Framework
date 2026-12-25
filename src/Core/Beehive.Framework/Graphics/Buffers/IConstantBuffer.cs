namespace Beehive.Framework.Graphics.Buffers;

public interface IConstantBuffer<out T> where T : class
{
    T Value { get; }
}
