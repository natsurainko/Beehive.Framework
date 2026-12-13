using Beehive.Framework.Metal.Graphics;
using Beehive.Framework.Rendering.Buffers;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public sealed class MetalStructuredBuffer<TWrapper, TLayout> : MetalUploadBuffer<TLayout>, IStructuredBuffer<TWrapper>
    where TWrapper : class, IMetalBufferData<TLayout>, new()
    where TLayout : unmanaged
{
    private readonly TWrapper?[] _wrappers;

    public uint Count => (uint)Values.Length;

    public TWrapper this[uint index]
    {
        get
        {
            if (_wrappers[index] is { } wrapper) return wrapper;

            wrapper = new TWrapper();
            wrapper.Initialize(Values, (int)index);
            return _wrappers[index] = wrapper;
        }
    }

    public MetalStructuredBuffer(MetalGraphicsDevice graphicsDevice, uint count) : base(graphicsDevice, count)
        => _wrappers = new TWrapper[Values.Length];
}
