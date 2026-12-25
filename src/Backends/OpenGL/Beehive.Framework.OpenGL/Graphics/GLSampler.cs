using System.Numerics;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>A sampler object carrying the state declared by a pass static sampler.</summary>
public sealed unsafe class GLSampler : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private bool _disposed;

    public uint Handle => _handle;

    public GLSampler(
        GL gl,
        TextureMinFilter minFilter,
        TextureMagFilter magFilter,
        TextureWrapMode wrapS,
        TextureWrapMode wrapT,
        TextureWrapMode wrapR,
        TextureCompareMode compareMode,
        GLEnum compareFunc,
        Vector4 borderColor,
        float minLod,
        float maxLod,
        float lodBias,
        float maxAnisotropy)
    {
        _gl = gl;
        _handle = _gl.CreateSampler();

        _gl.SamplerParameter(_handle, SamplerParameterI.MinFilter, (int)minFilter);
        _gl.SamplerParameter(_handle, SamplerParameterI.MagFilter, (int)magFilter);
        _gl.SamplerParameter(_handle, SamplerParameterI.WrapS, (int)wrapS);
        _gl.SamplerParameter(_handle, SamplerParameterI.WrapT, (int)wrapT);
        _gl.SamplerParameter(_handle, SamplerParameterI.WrapR, (int)wrapR);
        _gl.SamplerParameter(_handle, SamplerParameterI.CompareMode, (int)compareMode);
        _gl.SamplerParameter(_handle, SamplerParameterI.CompareFunc, (int)compareFunc);

        Vector4 color = borderColor;
        _gl.SamplerParameter(_handle, SamplerParameterF.BorderColor, &color.X);

        _gl.SamplerParameter(_handle, SamplerParameterF.MinLod, minLod);
        _gl.SamplerParameter(_handle, SamplerParameterF.MaxLod, maxLod);
        _gl.SamplerParameter(_handle, SamplerParameterF.LodBias, lodBias);
        _gl.SamplerParameter(_handle, SamplerParameterF.MaxAnisotropy, maxAnisotropy);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteSampler(_handle);
    }
}
