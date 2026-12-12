using Microsoft.Extensions.Logging;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

public sealed partial class GLGraphicsDevice : IDisposable
{
    private readonly ILogger<GLGraphicsDevice> _logger;
    private GL? _gl;
    private uint _emptyVertexArray;
    private bool _disposed;

    public GLGraphicsDevice(ILogger<GLGraphicsDevice> logger)
    {
        _logger = logger;
        LogDeviceCreated();
    }

    /// <summary>Loads a borrowed context that is current on the calling thread.</summary>
    public void LoadContext(IGLContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_gl is not null)
            throw new InvalidOperationException("An OpenGL context is already loaded.");

        GL gl = GL.GetApi(name => context.GetProcAddress(name));
        try
        {
            // Engine default rasterizer state. Generated pipelines compare each pass
            // against the previous state and only emit the changes between them.
            gl.Disable(EnableCap.DepthTest);
            gl.DepthFunc(DepthFunction.Less);
            gl.DepthMask(true);
            gl.Enable(EnableCap.CullFace);
            gl.CullFace(TriangleFace.Back);
            gl.FrontFace(FrontFaceDirection.CW);
            gl.Disable(EnableCap.Blend);

            _emptyVertexArray = gl.CreateVertexArray();
            _gl = gl;
        }
        catch
        {
            gl.Dispose();
            throw;
        }

        LogContextLoaded();
    }

    /// <summary>
    /// Releases device resources while the associated context is current on the calling thread.
    /// Does not destroy the context. Does nothing if no context is loaded.
    /// </summary>
    public void UnloadContext()
    {
        if (_gl is not { } gl) return;

        try
        {
            if (_emptyVertexArray != 0)
                gl.DeleteVertexArray(_emptyVertexArray);
        }
        finally
        {
            _emptyVertexArray = 0;
            _gl = null;
            gl.Dispose();
        }

        LogContextUnloaded();
    }

    public GL GetGL()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _gl ?? throw new InvalidOperationException("No OpenGL context is loaded.");
    }

    /// <summary>
    /// Shared vertex array for passes that do not use an input layout (for example
    /// fullscreen passes driven by SV_VertexID). Core Profile requires a bound VAO.
    /// </summary>
    public uint EmptyVertexArray => _emptyVertexArray;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // The context owner calls UnloadContext before destroying the window.
        LogDeviceDisposed();
    }
}

public partial class GLGraphicsDevice
{
    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Device Created")]
    private partial void LogDeviceCreated();

    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Context Loaded")]
    private partial void LogContextLoaded();

    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Context Unloaded")]
    private partial void LogContextUnloaded();

    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Device Disposed")]
    private partial void LogDeviceDisposed();

    [LoggerMessage(Level = LogLevel.Information, Message = "OpenGL Adapter: {Name}; DedicatedVideoMemory={DedicatedVideoMemoryMiB:F0} MiB")]
    private partial void LogAdapterSelected(string name, double dedicatedVideoMemoryMiB);
}
