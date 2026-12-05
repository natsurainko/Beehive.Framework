using Silk.NET.OpenGL;

namespace Beehive.Framework.OpenGL.Graphics;

/// <summary>A framebuffer binding color and/or depth texture attachments.</summary>
public sealed class GLFramebuffer : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private bool _disposed;

    public GLFramebuffer(GL gl, GLTexture2D[] colorAttachments, GLTexture2D? depthAttachment, bool combineDepthStencil = false)
    {
        _gl = gl;
        _handle = _gl.CreateFramebuffer();

        for (var i = 0; i < colorAttachments.Length; i++)
        {
            _gl.NamedFramebufferTexture(
                _handle,
                (FramebufferAttachment)((int)FramebufferAttachment.ColorAttachment0 + i),
                colorAttachments[i].Handle,
                0);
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
            _gl.NamedFramebufferTexture(
                _handle,
                combineDepthStencil
                    ? FramebufferAttachment.DepthStencilAttachment
                    : FramebufferAttachment.DepthAttachment,
                depthAttachment.Handle,
                0);
        }

        GLEnum status = _gl.CheckNamedFramebufferStatus(_handle, FramebufferTarget.Framebuffer);

        if (status != GLEnum.FramebufferComplete)
            throw new InvalidOperationException($"OpenGL framebuffer is incomplete: {status}.");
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
}
