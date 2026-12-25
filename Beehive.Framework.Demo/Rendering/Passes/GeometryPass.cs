using Beehive.Framework.Demo.Rendering.Inputs;
using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Buffers;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Rendering;
using static Beehive.Framework.Demo.Rendering.Inputs.Vertex;

namespace Beehive.Framework.Demo.Rendering.Passes;

[RenderPass]
public partial class GeometryPass : IRenderPass
{
    private static readonly Vertex[] CubeVertices =
    [
        // +Z
        V(-0.5f, -0.5f,  0.5f,  0f,  0f,  1f, 0f, 1f),
        V( 0.5f, -0.5f,  0.5f,  0f,  0f,  1f, 1f, 1f),
        V( 0.5f,  0.5f,  0.5f,  0f,  0f,  1f, 1f, 0f),
        V(-0.5f,  0.5f,  0.5f,  0f,  0f,  1f, 0f, 0f),
        // -Z
        V( 0.5f, -0.5f, -0.5f,  0f,  0f, -1f, 0f, 1f),
        V(-0.5f, -0.5f, -0.5f,  0f,  0f, -1f, 1f, 1f),
        V(-0.5f,  0.5f, -0.5f,  0f,  0f, -1f, 1f, 0f),
        V( 0.5f,  0.5f, -0.5f,  0f,  0f, -1f, 0f, 0f),
        // -X
        V(-0.5f, -0.5f, -0.5f, -1f,  0f,  0f, 0f, 1f),
        V(-0.5f, -0.5f,  0.5f, -1f,  0f,  0f, 1f, 1f),
        V(-0.5f,  0.5f,  0.5f, -1f,  0f,  0f, 1f, 0f),
        V(-0.5f,  0.5f, -0.5f, -1f,  0f,  0f, 0f, 0f),
        // +X
        V( 0.5f, -0.5f,  0.5f,  1f,  0f,  0f, 0f, 1f),
        V( 0.5f, -0.5f, -0.5f,  1f,  0f,  0f, 1f, 1f),
        V( 0.5f,  0.5f, -0.5f,  1f,  0f,  0f, 1f, 0f),
        V( 0.5f,  0.5f,  0.5f,  1f,  0f,  0f, 0f, 0f),
        // +Y
        V(-0.5f,  0.5f,  0.5f,  0f,  1f,  0f, 0f, 1f),
        V( 0.5f,  0.5f,  0.5f,  0f,  1f,  0f, 1f, 1f),
        V( 0.5f,  0.5f, -0.5f,  0f,  1f,  0f, 1f, 0f),
        V(-0.5f,  0.5f, -0.5f,  0f,  1f,  0f, 0f, 0f),
        // -Y
        V(-0.5f, -0.5f, -0.5f,  0f, -1f,  0f, 0f, 1f),
        V( 0.5f, -0.5f, -0.5f,  0f, -1f,  0f, 1f, 1f),
        V( 0.5f, -0.5f,  0.5f,  0f, -1f,  0f, 1f, 0f),
        V(-0.5f, -0.5f,  0.5f,  0f, -1f,  0f, 0f, 0f)
    ];

    private static readonly ushort[] CubeIndices =
    [
        // Each face is stored as bottom-left, bottom-right, top-right, top-left
        // as seen from outside. D3D12's default front face is clockwise.
        0,  2,  1,  0,  3,  2,
        4,  6,  5,  4,  7,  6,
        8,  10, 9,  8,  11, 10,
        12, 14, 13, 12, 15, 14,
        16, 18, 17, 16, 19, 18,
        20, 22, 21, 20, 23, 22
    ];

    private VertexBuffer<Vertex>? _cubeVertexBuffer;
    private IndexBuffer<ushort>? _cubeIndexBuffer;

    public void OnInitialized(IGraphicsResourceFactory factory)
    {
        _cubeVertexBuffer = factory.CreateVertexBuffer(CubeVertices);
        _cubeIndexBuffer = factory.CreateIndexBuffer(CubeIndices);
    }

    public void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder
    {
        recorder.SetPrimitiveTopology(PrimitiveTopology.TriangleList);
        recorder.SetVertexBuffer(0, _cubeVertexBuffer!);
        recorder.SetIndexBuffer(_cubeIndexBuffer!);
        recorder.DrawIndexedInstanced((uint)CubeIndices.Length, 1, 0, 0, 0);
    }

    public void OnDisposed()
    {
        _cubeVertexBuffer?.Dispose();
        _cubeIndexBuffer?.Dispose();
    }
}
