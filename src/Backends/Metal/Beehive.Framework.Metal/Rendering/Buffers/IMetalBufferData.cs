namespace Beehive.Framework.Metal.Rendering.Buffers;

/// <summary>Allows a generated wrapper to view one element of the packed layout array.</summary>
public interface IMetalBufferData<TLayout> where TLayout : unmanaged
{
    void Initialize(TLayout[] values, int index);
}
