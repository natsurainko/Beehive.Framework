using System.Diagnostics;
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Graphics.Command;
using Beehive.Framework.Rendering;
using Silk.NET.Direct3D12;
using Silk.NET.Maths;

namespace Beehive.Framework.Direct3D12.Rendering;

/// <summary>
/// Command recording assumes a live context between BeginCommand/EndCommand. Attachments are supplied
/// by the validated Pass plan; manual clears must target bound, writable aspects. Release does not validate these contracts.
/// </summary>
public sealed unsafe partial class D3D12RenderPassContext : IRenderPassContext
{
    private readonly CpuDescriptorHandle[] _colorAttachments = new CpuDescriptorHandle[8];
    private CpuDescriptorHandle _depthStencilAttachment;
    private bool _depthBound;
    private bool _disposed;
#if DEBUG
    private readonly bool[] _colorBound = new bool[8];
    private bool _depthReadOnly;
    private bool _stencilReadOnly;
    private bool _hasStencil;
    private bool _recording;
#endif
    private readonly ID3D12GraphicsCommandList5* _cmd;
    private D3D12CommandAllocator[] _commandAllocators;
    private readonly D3D12CommandList _commandList;

    public D3D12RenderPassContext(D3D12GraphicsDevice graphicsDevice, uint frameCount)
    {
        _commandAllocators = new D3D12CommandAllocator[frameCount];
        try
        {
            for (uint i = 0; i < frameCount; i++) _commandAllocators[i] = graphicsDevice.CreateCommandAllocator(CommandListType.Direct);
            _commandList = graphicsDevice.CreateCommandList(CommandListType.Direct);
            _cmd = _commandList.GetD3D12GraphicsCommandList();
        }
        catch { Dispose(); throw; }
    }

    public void ResetAttachments()
    {
        AssertRecording();
        // Every used color slot is overwritten before BindAttachments; unused handles need no per-Pass clearing.
        _depthBound = false;
#if DEBUG
        Array.Clear(_colorBound);
        _depthReadOnly = _stencilReadOnly = _hasStencil = false;
#endif
    }

    public void SetColorAttachment(uint slot, CpuDescriptorHandle handle)
    {
        AssertRecording();
        Debug.Assert(slot < 8, "Color attachment slots are in [0, 8).");
        _colorAttachments[slot] = handle;
#if DEBUG
        _colorBound[slot] = true;
#endif
    }

    public void SetDepthStencilAttachment(CpuDescriptorHandle handle, bool depthReadOnly = false,
        bool stencilReadOnly = false, bool hasStencil = false)
    {
        AssertRecording();
        _depthStencilAttachment = handle;
        _depthBound = true;
#if DEBUG
        _depthReadOnly = depthReadOnly;
        _stencilReadOnly = stencilReadOnly;
        _hasStencil = hasStencil;
#endif
    }

    public void BindAttachments(uint colorCount)
    {
        AssertRecording();
        Debug.Assert(colorCount <= 8, "At most eight color attachments are supported.");
#if DEBUG
        for (uint i = 0; i < colorCount; i++) Debug.Assert(_colorBound[i], "Color attachment slots must be contiguous.");
#endif
        var depth = _depthStencilAttachment;
        fixed (CpuDescriptorHandle* colors = _colorAttachments)
            _cmd->OMSetRenderTargets(colorCount, colorCount == 0 ? null : colors, false, _depthBound ? &depth : null);
    }

    public void SetDefaultViewport(uint width, uint height)
    {
        AssertRecording();
        Debug.Assert(width > 0 && height > 0 && width <= int.MaxValue && height <= int.MaxValue, "Viewport/scissor extent must be representable and positive.");
        var viewport = new Viewport { Width = width, Height = height, MinDepth = 0, MaxDepth = 1 };
        var scissor = new Box2D<int>(new Vector2D<int>(0, 0), new Vector2D<int>((int)width, (int)height));
        _cmd->RSSetViewports(1, &viewport);
        _cmd->RSSetScissorRects(1, &scissor);
    }

    /// <summary>The runtime waits for this frame slot before reset; nested recording and use after disposal are invalid.</summary>
    public void BeginCommand(uint frameIndex, out ID3D12GraphicsCommandList5* commandList)
    {
#if DEBUG
        Debug.Assert(!_disposed && !_recording, "BeginCommand requires a live, idle context.");
#endif
        _commandList.BeginCommand(_commandAllocators[frameIndex]);
#if DEBUG
        _recording = true;
#endif
        commandList = _cmd;
    }

    public void EndCommand()
    {
        AssertRecording();
        _commandList.EndCommand();
#if DEBUG
        _recording = false;
#endif
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
#if DEBUG
        _recording = false;
#endif
        _commandList?.Dispose();
        foreach (var allocator in _commandAllocators) allocator?.Dispose();
        _commandAllocators = [];
    }

    [Conditional("DEBUG")]
    private void AssertRecording()
    {
#if DEBUG
        Debug.Assert(!_disposed && _recording, "GPU commands require a live context between BeginCommand and EndCommand.");
#endif
    }
}

public unsafe partial class D3D12RenderPassContext
{
    // Manual clears obey the same attachment/write-access contract as generated XML clears.
    public void ClearColorAttachment(uint slot, ref readonly Vector4D<float> color)
    {
        AssertRecording();
#if DEBUG
        Debug.Assert(slot < 8 && _colorBound[slot], "The color attachment must be bound.");
#endif
        float* values = stackalloc float[4] { color.X, color.Y, color.Z, color.W };
        _cmd->ClearRenderTargetView(_colorAttachments[slot], values, 0, null);
    }

    public void ClearDepthAttachment(float depth) => ClearDepthStencil(ClearFlags.Depth, depth, 0);
    public void ClearStencilAttachment(byte stencil) => ClearDepthStencil(ClearFlags.Stencil, 1, stencil);
    public void ClearDepthStencilAttachment(float depth, byte stencil) => ClearDepthStencil(ClearFlags.Depth | ClearFlags.Stencil, depth, stencil);

    private void ClearDepthStencil(ClearFlags flags, float depth, byte stencil)
    {
        AssertRecording();
        Debug.Assert(_depthBound, "The depth/stencil attachment must be bound.");
#if DEBUG
        Debug.Assert((flags & ClearFlags.Depth) == 0 || !_depthReadOnly, "Depth must be writable.");
        Debug.Assert((flags & ClearFlags.Stencil) == 0 || (!_stencilReadOnly && _hasStencil), "Stencil must be present and writable.");
#endif
        Debug.Assert(float.IsFinite(depth) && depth >= 0 && depth <= 1, "Depth must be finite and in [0, 1].");
        _cmd->ClearDepthStencilView(_depthStencilAttachment, flags, depth, stencil, 0, null);
    }

    
    public void Draw() => throw new NotImplementedException();
    public void DrawIndexed() => throw new NotImplementedException();
    public void DrawIndirect() => throw new NotImplementedException();
    public void Dispatch() => throw new NotImplementedException();
    public void DispatchIndirect() => throw new NotImplementedException();
    public void FillBuffer() => throw new NotImplementedException();
}
