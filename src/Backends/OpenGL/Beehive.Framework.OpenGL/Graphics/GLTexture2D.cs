using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>
/// A 2D texture or 2D texture array usable as a color/depth attachment, a sampled
/// resource and an image (unordered access) resource.
/// </summary>
public sealed class GLTexture2D : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private bool _disposed;

    public uint Handle => _handle;

    public uint Width { get; }

    public uint Height { get; }

    /// <summary>Number of array slices; 1 for a single-slice array or a plain 2D texture.</summary>
    public uint ArraySize { get; }

    /// <summary>
    /// Whether the texture uses the array target. A <c>Texture2DArray</c> resource with
    /// one slice still needs the array target to match a <c>sampler2DArray</c> shader.
    /// </summary>
    public bool IsArray { get; }

    /// <summary>Texture target matching <see cref="IsArray"/>.</summary>
    public TextureTarget Target => IsArray ? TextureTarget.Texture2DArray : TextureTarget.Texture2D;

    /// <summary>The sized internal format the immutable storage was created with.</summary>
    public InternalFormat InternalFormat { get; }

    public GLTexture2D(
        GL gl,
        uint width,
        uint height,
        InternalFormat internalFormat,
        uint arraySize = 1,
        bool isArray = false)
    {
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        ArgumentOutOfRangeException.ThrowIfZero(arraySize);

        _gl = gl;
        Width = width;
        Height = height;
        ArraySize = arraySize;
        IsArray = isArray || arraySize > 1;
        InternalFormat = internalFormat;

        TextureTarget target = Target;
        _handle = _gl.CreateTexture(target);

        // Immutable storage is always texture-complete, including when a static
        // sampler uses a mipmapping minification filter with a single mip level.
        if (IsArray)
            _gl.TextureStorage3D(_handle, 1, (GLEnum)internalFormat, width, height, arraySize);
        else
            _gl.TextureStorage2D(_handle, 1, (GLEnum)internalFormat, width, height);

        _gl.TextureParameter(_handle, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TextureParameter(_handle, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TextureParameter(_handle, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TextureParameter(_handle, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteTexture(_handle);
    }
}
