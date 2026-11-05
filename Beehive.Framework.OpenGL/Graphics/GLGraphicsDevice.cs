using Microsoft.Extensions.Logging;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

public partial class GLGraphicsDevice : IDisposable
{
    private readonly GL _gl;
    private readonly ILogger<GLGraphicsDevice> _logger;

    public GLGraphicsDevice(GL gl, ILogger<GLGraphicsDevice> logger)
    {
        _gl = gl;
        _logger = logger;
        
        LogDeviceCreated();
    }

    public void Dispose()
    {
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
