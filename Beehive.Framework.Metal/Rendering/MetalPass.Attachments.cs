using Beehive.Framework.Metal.Graphics;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering;

public readonly record struct MetalColorTarget(MetalTexture Texture, MTLClearColor? Clear);
public readonly record struct MetalDepthTarget(MetalTexture Texture, double? ClearDepth, byte? ClearStencil);

public sealed partial class MetalPass
{
    private void ConfigureAttachments()
    {
        _renderPassDescriptor = new MTLRenderPassDescriptor();
        for (int i = 0; i < _colorTargets.Length; i++)
        {
            var target = _colorTargets[i];
            var color = _renderPassDescriptor.ColorAttachments[(nuint)i];
            color.Texture = target.Texture.Texture;
            color.StoreAction = MTLStoreAction.Store;
            color.LoadAction = target.Clear.HasValue ? MTLLoadAction.Clear : MTLLoadAction.Load;
            if (target.Clear is { } clear)
                color.ClearColor = clear;
        }

        if (_depthTarget is not { } depthTarget) return;

        depthTarget.Texture.MarkDepthWritten();
        var depth = _renderPassDescriptor.DepthAttachment;
        depth.Texture = depthTarget.Texture.Texture;
        depth.StoreAction = MTLStoreAction.Store;
        depth.LoadAction = depthTarget.ClearDepth.HasValue ? MTLLoadAction.Clear : MTLLoadAction.Load;
        if (depthTarget.ClearDepth is { } clearDepth)
            depth.ClearDepth = clearDepth;

        if (!depthTarget.Texture.HasStencil) return;

        var stencil = _renderPassDescriptor.StencilAttachment;
        stencil.Texture = depthTarget.Texture.Texture;
        stencil.StoreAction = MTLStoreAction.Store;
        stencil.LoadAction = depthTarget.ClearStencil.HasValue ? MTLLoadAction.Clear : MTLLoadAction.Load;
        if (depthTarget.ClearStencil is { } clearStencil)
            stencil.ClearStencil = clearStencil;
    }

    // A clear after a draw must start another encoder. Preserve attachments not explicitly cleared.
    private void PrepareClear()
    {
        if (_renderEncoder.IsNull) return;

        _renderEncoder.EndEncoding();
        _renderEncoder = default;
        for (int i = 0; i < _colorTargets.Length; i++)
        {
            var color = _renderPassDescriptor.ColorAttachments[(nuint)i];
            color.LoadAction = MTLLoadAction.Load;
        }

        if (_depthTarget is not { } depthTarget) return;

        var depth = _renderPassDescriptor.DepthAttachment;
        depth.LoadAction = MTLLoadAction.Load;
        if (!depthTarget.Texture.HasStencil) return;

        var stencil = _renderPassDescriptor.StencilAttachment;
        stencil.LoadAction = MTLLoadAction.Load;
    }

    internal void ClearColor(uint slot, MTLClearColor value)
    {
        if (slot >= _colorTargets.Length)
            throw new ArgumentOutOfRangeException(nameof(slot));

        PrepareClear();
        var color = _renderPassDescriptor.ColorAttachments[slot];
        color.LoadAction = MTLLoadAction.Clear;
        color.ClearColor = value;
    }

    internal void ClearDepthStencil(uint slot, float? depth, byte? stencil)
    {
        if (slot != _colorTargets.Length || _depthTarget is not { } target || (stencil.HasValue && !target.Texture.HasStencil))
            throw new ArgumentOutOfRangeException(nameof(slot));

        PrepareClear();
        if (depth.HasValue)
        {
            var attachment = _renderPassDescriptor.DepthAttachment;
            attachment.LoadAction = MTLLoadAction.Clear;
            attachment.ClearDepth = depth.Value;
        }
        if (stencil.HasValue)
        {
            var attachment = _renderPassDescriptor.StencilAttachment;
            attachment.LoadAction = MTLLoadAction.Clear;
            attachment.ClearStencil = stencil.Value;
        }
    }
}
