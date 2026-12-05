using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>A 2D texture usable as a color/depth attachment and as a shader resource.</summary>
public sealed class GLTexture2D : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private bool _disposed;

    public uint Handle => _handle;

    public uint Width { get; }

    public uint Height { get; }

    public GLTexture2D(
        GL gl,
        uint width,
        uint height,
        InternalFormat internalFormat)
    {
        _gl = gl;
        Width = width;
        Height = height;

        _handle = _gl.CreateTexture(TextureTarget.Texture2D);

        // Immutable storage is always texture-complete, including when a static
        // sampler uses a mipmapping minification filter with a single mip level.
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
