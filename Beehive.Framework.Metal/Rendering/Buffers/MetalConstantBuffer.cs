using Beehive.Framework.Graphics.Buffers;
using Beehive.Framework.Metal.Graphics;

namespace Beehive.Framework.Metal.Rendering.Buffers;

public sealed class MetalConstantBuffer<TWrapper, TLayout> : MetalUploadBuffer<TLayout>, IConstantBuffer<TWrapper>
    where TWrapper : class, IMetalBufferData<TLayout>, new()
    where TLayout : unmanaged
{
    public TWrapper Value { get; } = new();

    public MetalConstantBuffer(MetalGraphicsDevice graphicsDevice) : base(graphicsDevice, 1)
        => Value.Initialize(Values, 0);
}
