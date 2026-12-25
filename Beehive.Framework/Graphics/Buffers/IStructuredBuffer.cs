namespace Beehive.Framework.Graphics.Buffers;

public interface IStructuredBuffer<out T> where T : class
{
    uint Count { get; }
    
    T this[uint index] { get; }
}
