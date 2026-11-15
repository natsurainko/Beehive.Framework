namespace Beehive.Framework.Rendering.Buffers;

public interface IStructuredBuffer<out T> where T : class
{
    uint Count { get; }
    
    T this[uint index] { get; }
}
