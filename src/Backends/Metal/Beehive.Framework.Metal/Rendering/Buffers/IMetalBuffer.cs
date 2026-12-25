using Metal.NET;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public interface IMetalBuffer
{
    MTLBuffer Buffer { get; }
}
