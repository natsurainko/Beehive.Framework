using Metal.NET;

namespace Beehive.Framework.Metal.Graphics;

public sealed class MetalSampler : IDisposable
{
    private bool _disposed;

    internal MTLSamplerState State { get; }

    public MetalSampler(
        MTLDevice device,
        MTLSamplerMinMagFilter minFilter,
        MTLSamplerMinMagFilter magFilter,
        MTLSamplerMipFilter mipFilter,
        MTLSamplerAddressMode addressU,
        MTLSamplerAddressMode addressV,
        MTLSamplerAddressMode addressW,
        MTLSamplerBorderColor borderColor,
        MTLCompareFunction comparisonFunction,
        uint maxAnisotropy,
        float minLod,
        float maxLod)
    {
        using var descriptor = new MTLSamplerDescriptor
        {
            MinFilter = minFilter,
            MagFilter = magFilter,
            MipFilter = mipFilter,
            SAddressMode = addressU,
            TAddressMode = addressV,
            RAddressMode = addressW,
            BorderColor = borderColor,
            CompareFunction = comparisonFunction,
            MaxAnisotropy = maxAnisotropy,
            LodMinClamp = minLod,
            LodMaxClamp = maxLod
        };

        State = device.MakeSamplerState(descriptor);
        if (State.IsNull)
            throw new InvalidOperationException("Metal could not create a sampler state.");
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        State.Dispose();
    }
}
