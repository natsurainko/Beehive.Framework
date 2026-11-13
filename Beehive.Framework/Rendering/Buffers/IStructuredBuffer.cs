namespace Beehive.Framework.Rendering.Buffers;

public interface IStructuredBuffer<out T> where T : class
{
    int Count { get; }
    
    T this[int index] { get; }
}
