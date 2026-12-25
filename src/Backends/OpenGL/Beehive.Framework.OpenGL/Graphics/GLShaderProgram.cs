using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>
/// A linked OpenGL shader program built from the GLSL emitted by the shader build task.
/// Supports graphics (vertex + fragment) and compute (single compute stage) programs.
/// </summary>
public sealed class GLShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private bool _disposed;

    public uint Handle => _handle;

    public GLShaderProgram(GL gl, string vertexSource, string fragmentSource)
    {
        _gl = gl;

        uint vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
        uint fragmentShader;

        try
        {
            fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);
        }
        catch
        {
            _gl.DeleteShader(vertexShader);
            throw;
        }

        try
        {
            _handle = LinkProgram(vertexShader, fragmentShader);
        }
        finally
        {
            _gl.DeleteShader(vertexShader);
            _gl.DeleteShader(fragmentShader);
        }
    }

    public GLShaderProgram(GL gl, string computeSource)
    {
        _gl = gl;

        uint computeShader = CompileShader(ShaderType.ComputeShader, computeSource);

        try
        {
            _handle = LinkProgram(computeShader);
        }
        finally
        {
            _gl.DeleteShader(computeShader);
        }
    }

    public void Use() => _gl.UseProgram(_handle);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteProgram(_handle);
    }

    private uint LinkProgram(params uint[] shaders)
    {
        uint program = _gl.CreateProgram();

        foreach (uint shader in shaders)
            _gl.AttachShader(program, shader);

        _gl.LinkProgram(program);

        foreach (uint shader in shaders)
            _gl.DetachShader(program, shader);

        _gl.GetProgram(program, GLEnum.LinkStatus, out int status);
        if (status != 0) return program;

        string info = _gl.GetProgramInfoLog(program);
        _gl.DeleteProgram(program);
        throw new InvalidOperationException($"Failed to link OpenGL program: {info}");
    }

    private uint CompileShader(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);

        _gl.GetShader(shader, GLEnum.CompileStatus, out int status);
        if (status != 0) return shader;

        string info = _gl.GetShaderInfoLog(shader);
        _gl.DeleteShader(shader);
        throw new InvalidOperationException($"Failed to compile OpenGL {type} shader: {info}");
    }
}
