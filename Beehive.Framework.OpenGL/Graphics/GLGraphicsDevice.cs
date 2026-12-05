using Microsoft.Extensions.Logging;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

public partial class GLGraphicsDevice : IDisposable
{
    private readonly GL _gl;
    private readonly ILogger<GLGraphicsDevice> _logger;
    private readonly uint _emptyVertexArray;

    public GLGraphicsDevice(GL gl, ILogger<GLGraphicsDevice> logger)
    {
        _gl = gl;
        _logger = logger;
        _emptyVertexArray = gl.CreateVertexArray();

        // Engine default rasterizer state. Generated pipelines compare each pass
        // against the previous state and only emit the changes between them.
        gl.Disable(EnableCap.DepthTest);
        gl.DepthFunc(DepthFunction.Less);
        gl.DepthMask(true);
        gl.Enable(EnableCap.CullFace);
        gl.CullFace(TriangleFace.Back);
        gl.FrontFace(FrontFaceDirection.CW);
        gl.Disable(EnableCap.Blend);

        LogDeviceCreated();
    }

    public GL GetGL() => _gl;

    /// <summary>
    /// Shared vertex array for passes that do not use an input layout (for example
    /// fullscreen passes driven by SV_VertexID). Core Profile requires a bound VAO.
    /// </summary>
    public uint EmptyVertexArray => _emptyVertexArray;

    public void Dispose()
    {
        _gl.DeleteVertexArray(_emptyVertexArray);
        _gl.Dispose();

        LogDeviceDisposed();
    }
}


public partial class GLGraphicsDevice
{
    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Device Created")]
    private partial void LogDeviceCreated();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Device Disposed")]
    private partial void LogDeviceDisposed();

    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Adapter: {Name}; DedicatedVideoMemory={DedicatedVideoMemoryMiB:F0} MiB")]
    private partial void LogAdapterSelected(string name, double dedicatedVideoMemoryMiB);
}
