using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>
/// A framebuffer binding color and/or depth texture attachments. Array textures are
/// attached as their first slice, matching the Direct3D12 render-target-array behavior.
/// </summary>
public sealed class GLFramebuffer : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private readonly GLTexture2D[] _colorAttachments;
    private readonly GLTexture2D? _depthAttachment;
    private bool _disposed;

    public GLFramebuffer(GL gl, GLTexture2D[] colorAttachments, GLTexture2D? depthAttachment)
    {
        _gl = gl;
        _colorAttachments = colorAttachments;
        _depthAttachment = depthAttachment;
        _handle = _gl.CreateFramebuffer();

        for (var i = 0; i < colorAttachments.Length; i++)
        {
            Attach(
                colorAttachments[i],
                (FramebufferAttachment)((int)FramebufferAttachment.ColorAttachment0 + i));
        }

        if (colorAttachments.Length > 0)
        {
            GLEnum[] drawBuffers = new GLEnum[colorAttachments.Length];
            for (var i = 0; i < drawBuffers.Length; i++)
                drawBuffers[i] = (GLEnum)((int)GLEnum.ColorAttachment0 + i);

            _gl.NamedFramebufferDrawBuffers(_handle, drawBuffers);
        }
        else
        {
            _gl.NamedFramebufferDrawBuffer(_handle, GLEnum.None);
            _gl.NamedFramebufferReadBuffer(_handle, GLEnum.None);
        }

        if (depthAttachment is not null)
        {
            Attach(
                depthAttachment,
                IsDepthStencilFormat(depthAttachment.InternalFormat)
                    ? FramebufferAttachment.DepthStencilAttachment
                    : FramebufferAttachment.DepthAttachment);
        }

        GLEnum status = _gl.CheckNamedFramebufferStatus(_handle, FramebufferTarget.Framebuffer);

        if (status != GLEnum.FramebufferComplete)
            throw new InvalidOperationException($"OpenGL framebuffer is incomplete: {status}.");
    }

    /// <summary>
    /// Returns an existing framebuffer when it already binds exactly the given textures,
    /// otherwise disposes and recreates it. Pipeline-texture bindings can change at
    /// runtime, so parameter render targets are resolved lazily before every pass.
    /// </summary>
    public static GLFramebuffer Ensure(
        GLFramebuffer? framebuffer,
        GL gl,
        ReadOnlySpan<GLTexture2D> colorAttachments,
        GLTexture2D? depthAttachment)
    {
        if (framebuffer is not null && framebuffer.HasAttachments(colorAttachments, depthAttachment))
            return framebuffer;

        framebuffer?.Dispose();
        return new GLFramebuffer(gl, colorAttachments.ToArray(), depthAttachment);
    }

    public void Bind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _handle);

        // Match the Direct3D render-target conventions: the texture origin is the
        // top-left corner and depth values are stored in the [0, 1] clip-space range.
        _gl.ClipControl(ClipControlOrigin.UpperLeft, ClipControlDepth.ZeroToOne);
    }

    public static void Unbind(GL gl)
    {
        // Restore the standard OpenGL conventions for the window system framebuffer.
        gl.ClipControl(ClipControlOrigin.LowerLeft, ClipControlDepth.NegativeOneToOne);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gl.DeleteFramebuffer(_handle);
    }

    private void Attach(GLTexture2D texture, FramebufferAttachment attachment)
    {
        if (texture.IsArray)
            _gl.NamedFramebufferTextureLayer(_handle, attachment, texture.Handle, 0, 0);
        else
            _gl.NamedFramebufferTexture(_handle, attachment, texture.Handle, 0);
    }

    private bool HasAttachments(ReadOnlySpan<GLTexture2D> colorAttachments, GLTexture2D? depthAttachment)
    {
        if (_disposed) return false;
        if (_colorAttachments.Length != colorAttachments.Length) return false;

        for (var i = 0; i < colorAttachments.Length; i++)
        {
            if (_colorAttachments[i].Handle != colorAttachments[i].Handle)
                return false;
        }

        return _depthAttachment?.Handle == depthAttachment?.Handle;
    }

    private static bool IsDepthStencilFormat(InternalFormat format) =>
        format == InternalFormat.Depth24Stencil8;
}
