using Beehive.Framework.Metal.Rendering.Buffers;
using Beehive.Framework.Metal.Windowing;
using Metal.NET;

namespace Beehive.Framework.Metal.Graphics;

/// <summary>Pass bindings hold the wrapper, never a drawable or a stale texture from before a resize.</summary>
public sealed class MetalTexture : IDisposable
{
    private readonly MetalWindowSurface? _windowSurface;
    private readonly MTLDevice _device;
    private readonly MTLTextureUsage _usage;
    private readonly uint _arrayLength;

    private MTLTexture _texture;
    private MTLTexture _depthCopy;
    private MTLBuffer _depthTransfer;
    private bool _depthDirty;

    public MTLPixelFormat Format { get; }
    public MTLTexture Texture => _windowSurface is null ? _texture : _windowSurface.BackBuffer;
    internal bool HasStencil => Format == MTLPixelFormat.Depth32Float_Stencil8;

    public MetalTexture(MetalWindowSurface windowSurface)
    {
        _windowSurface = windowSurface;
        Format = MetalWindowSurface.BackBufferFormat;
    }

    public MetalTexture(MTLDevice device, uint width, uint height, MTLPixelFormat format, MTLTextureUsage usage, uint arrayLength = 0)
    {
        _device = device;
        _usage = usage;
        _arrayLength = arrayLength;
        Format = format;
        Resize(width, height);
    }

    public void Resize(uint width, uint height)
    {
        if (_windowSurface is not null) return;
        if (!_texture.IsNull && _texture.Width == width && _texture.Height == height) return;

        var replacement = CreateTexture(width, height, Format, _usage);
        // Commands retain their referenced resources, so in-flight frames can finish on the old storage.
        ReleaseStorage();
        _texture = replacement;
        _depthDirty = true;
    }

    private MTLTexture CreateTexture(nuint width, nuint height, MTLPixelFormat format, MTLTextureUsage usage)
    {
        using var descriptor = new MTLTextureDescriptor
        {
            TextureType = _arrayLength == 0 ? MTLTextureType.MTL2D : MTLTextureType.MTL2DArray,
            ArrayLength = Math.Max(_arrayLength, 1u),
            PixelFormat = format,
            Width = width,
            Height = height,
            StorageMode = MTLStorageMode.Private,
            Usage = usage
        };
        var texture = _device.MakeTexture(descriptor);
        if (texture.IsNull)
            throw new InvalidOperationException($"Cannot allocate Metal texture {width}x{height}, {format} ({usage}).");

        return texture;
    }

    internal void MarkDepthWritten() => _depthDirty = true;

    // The HLSL Texture2D<float> binding becomes texture2d<float> in MSL. Copy the depth
    // plane into a color texture instead of creating an unsupported depth-to-color view.
    internal MTLTexture ShaderTexture(MTLCommandBuffer commands)
    {
        if (Format != MTLPixelFormat.Depth32Float && !HasStencil) return Texture;
        if (!_depthDirty) return _depthCopy;

        const uint bytesPerDepthPixel = 4;
        const uint rowAlignment = 256;
        nuint width = _texture.Width;
        nuint height = _texture.Height;
        nuint bytesPerRow = (width * bytesPerDepthPixel + rowAlignment - 1) & ~(nuint)(rowAlignment - 1);
        nuint byteCount = checked(bytesPerRow * height);
        if (_depthCopy.IsNull)
            _depthCopy = CreateTexture(width, height, MTLPixelFormat.R32Float, MTLTextureUsage.ShaderRead);
        if (_depthTransfer.IsNull)
        {
            _depthTransfer = _device.MakeBuffer(byteCount, MTLResourceOptions.StorageModePrivate);
            if (_depthTransfer.IsNull)
                throw new InvalidOperationException("Cannot allocate Metal depth transfer buffer.");
        }

        var blit = commands.MakeBlitCommandEncoder();
        if (blit.IsNull)
            throw new InvalidOperationException("Cannot create Metal depth transfer encoder.");

        var size = new MTLSize(width, height, 1);
        try
        {
            for (nuint slice = 0; slice < _texture.ArrayLength; slice++)
            {
                // One 2D slice at a time: the image stride is zero in both directions.
                blit.Copy(_texture, slice, 0, default, size, _depthTransfer, 0, bytesPerRow, 0,
                    HasStencil ? MTLBlitOption.DepthFromDepthStencil : MTLBlitOption.None);
                blit.Copy(_depthTransfer, 0, bytesPerRow, 0, size, _depthCopy, slice, 0, default);
            }
        }
        finally
        {
            blit.EndEncoding();
        }

        _depthDirty = false;
        return _depthCopy;
    }

    private void ReleaseStorage()
    {
        if (!_texture.IsNull) _texture.Dispose();
        if (!_depthCopy.IsNull) _depthCopy.Dispose();
        MetalBufferStorage.Release(ref _depthTransfer);

        _texture = default;
        _depthCopy = default;
    }

    public void Dispose() => ReleaseStorage();
}
