using Beehive.Framework.Metal.Graphics.Command;
using Beehive.Framework.Rendering;
using Metal.NET;

namespace Beehive.Framework.Metal.Rendering;

/// <summary>Owns the shaders and Metal pipeline states for a generated render pass.</summary>
public sealed partial class MetalPass : IDisposable
{
    private readonly MetalColorTarget[] _colorTargets;
    private readonly MetalDepthTarget? _depthTarget;

    private MetalShader? _vertexShader;
    private MetalShader? _fragmentShader;
    private MetalShader? _computeShader;
    private MTLRenderPipelineState _renderPipelineState;
    private MTLDepthStencilState _depthStencilState;
    private MTLComputePipelineState _computePipelineState;

    private MTLCommandBuffer _commandBuffer;
    private MTLRenderPassDescriptor _renderPassDescriptor;
    private MTLRenderCommandEncoder _renderEncoder;
    private MTLComputeCommandEncoder _computeEncoder;
    private MTLBuffer _vertexBuffer;
    private uint _vertexBufferOffset;
    private bool _disposed;

    internal MTLSize Threads => _computeShader?.Threads
        ?? throw new InvalidOperationException("Not a compute pass.");

    internal MTLComputeCommandEncoder ComputeEncoder => !_computeEncoder.IsNull ? _computeEncoder
        : throw new InvalidOperationException("No compute encoder is active.");

    private MetalPass(MetalColorTarget[] colorTargets, MetalDepthTarget? depthTarget)
    {
        _colorTargets = colorTargets;
        _depthTarget = depthTarget;
    }

    public static MetalPass Common(MetalColorTarget[] colors, MetalDepthTarget? depth)
        => new(colors, depth);

    public void Execute(MTLCommandBuffer commandBuffer, IRenderPass pass)
    {
        _commandBuffer = commandBuffer;
        try
        {
            if (_computeShader is not null)
            {
                BeginComputePass(_computeShader);
            }
            else if (_colorTargets.Length != 0 || _depthTarget.HasValue)
            {
                _vertexShader?.PrepareTextures(commandBuffer);
                _fragmentShader?.PrepareTextures(commandBuffer);
                ConfigureAttachments();
            }

            pass.Execute(new MetalCommandRecorder(this));

            // Even a pass with no draw calls may have attachment clears to execute.
            if (!_renderPassDescriptor.IsNull && _renderEncoder.IsNull)
                BeginRenderPass();
        }
        finally
        {
            if (!_computeEncoder.IsNull) _computeEncoder.EndEncoding();
            if (!_renderEncoder.IsNull) _renderEncoder.EndEncoding();
            if (!_renderPassDescriptor.IsNull) _renderPassDescriptor.Dispose();

            _vertexBuffer = default;
            _vertexBufferOffset = 0;
            _renderPassDescriptor = default;
            _computeEncoder = default;
            _renderEncoder = default;
            _commandBuffer = default;
        }
    }

    private void BeginComputePass(MetalShader shader)
    {
        shader.PrepareTextures(_commandBuffer);
        _computeEncoder = _commandBuffer.MakeComputeCommandEncoder();
        if (_computeEncoder.IsNull)
            throw new InvalidOperationException("Cannot open Metal compute encoder.");

        _computeEncoder.SetComputePipelineState(_computePipelineState);
        shader.Bind(_computeEncoder);
    }

    private void BeginRenderPass()
    {
        _renderEncoder = _commandBuffer.MakeRenderCommandEncoder(_renderPassDescriptor);
        if (_renderEncoder.IsNull)
            throw new InvalidOperationException("Cannot open Metal render encoder.");
        if (_renderPipelineState.IsNull) return; // A common pass only clears attachments.

        _renderEncoder.SetRenderPipelineState(_renderPipelineState);
        _renderEncoder.SetFrontFacing(MTLWinding.Clockwise);
        _renderEncoder.SetCullMode(MTLCullMode.Back);
        if (!_depthStencilState.IsNull)
            _renderEncoder.SetDepthStencilState(_depthStencilState);

        _vertexShader!.Bind(_renderEncoder, MTLRenderStages.Vertex);
        _fragmentShader?.Bind(_renderEncoder, MTLRenderStages.Fragment);
        if (!_vertexBuffer.IsNull)
            _renderEncoder.SetVertexBuffer(_vertexBuffer, _vertexBufferOffset, MetalShaderAbi.VertexBufferSlot);
    }

    internal MTLRenderCommandEncoder GetRenderEncoder()
    {
        if (_renderPipelineState.IsNull)
            throw new InvalidOperationException("Draw requires a graphics pass.");
        if (_renderEncoder.IsNull)
            BeginRenderPass();

        return _renderEncoder;
    }

    internal void SetVertexBuffer(uint slot, MTLBuffer buffer, uint offset)
    {
        if (slot != 0)
            throw new NotSupportedException("Metal input layouts use one interleaved vertex stream at slot 0.");

        _vertexBuffer = buffer;
        _vertexBufferOffset = offset;
        if (!_renderEncoder.IsNull)
            _renderEncoder.SetVertexBuffer(buffer, offset, MetalShaderAbi.VertexBufferSlot);
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        if (!_renderPipelineState.IsNull) _renderPipelineState.Dispose();
        if (!_depthStencilState.IsNull) _depthStencilState.Dispose();
        if (!_computePipelineState.IsNull) _computePipelineState.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _computeShader?.Dispose();
    }
}
