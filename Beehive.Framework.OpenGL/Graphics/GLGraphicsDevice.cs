using Beehive.Framework.OpenGL.Windowing;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Logging;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

public sealed partial class GLGraphicsDevice : IDisposable
{
    private readonly ILogger<GLGraphicsDevice> _logger;
    private readonly GLWindowSurface _windowSurface;
    
    private readonly GL _gl;
    private readonly uint _emptyVertexArray;
    
    private bool _disposed;

    public GLGraphicsDevice(IWindowSurface windowSurface, ILogger<GLGraphicsDevice> logger)
    {
        _logger = logger;
        _windowSurface = windowSurface as GLWindowSurface ?? throw new InvalidOperationException();
        
        _gl = CreateGLContext();
        _emptyVertexArray = _gl.CreateVertexArray();
        
        LogDeviceCreated();
    }

    public GL GetGL() => _gl;

    private GL CreateGLContext()
    {
        GL gl = _windowSurface.CreateGL();
        gl.Disable(EnableCap.DepthTest);
        gl.DepthFunc(DepthFunction.Less);
        gl.DepthMask(true);
        gl.Enable(EnableCap.CullFace);
        gl.CullFace(TriangleFace.Back);
        gl.FrontFace(FrontFaceDirection.CW);
        gl.Disable(EnableCap.Blend);
        
        return gl;
    }
    
    public uint EmptyVertexArray => _emptyVertexArray;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        if (_emptyVertexArray != 0)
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
