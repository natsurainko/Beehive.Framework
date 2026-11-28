using Beehive.Framework.Demo.Rendering.Inputs;
using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Rendering;
using Beehive.Framework.Rendering.Buffers;
using Beehive.Framework.Runtime;
using Silk.NET.Maths;
using static Beehive.Framework.Demo.Rendering.Inputs.Vertex;

namespace Beehive.Framework.Demo.Rendering.Passes;

[RenderPass]
public partial class PresentPass : IRenderPass, IGameUpdate
{
    private const float AspectRatio = 16f / 9f;
    private const float CameraDistance = 3f;
    private const float RotationSpeed = 0.8f;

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

    private readonly Vector4D<float> _clearColor = new(0.08f, 0.09f, 0.12f, 1f);
    private VertexBuffer<Vertex>? _cubeVertexBuffer;
    private IndexBuffer<ushort>? _cubeIndexBuffer;

    public void OnInitialized(IGraphicsResourceFactory factory)
    {
        _cubeVertexBuffer = factory.CreateVertexBuffer(CubeVertices);
        _cubeIndexBuffer = factory.CreateIndexBuffer(CubeIndices);
    }
    
    public void Update(in GameUpdateTime gameUpdateTime)
    {
        // float rotation = (float)gameUpdateTime.Total * RotationSpeed;
        //
        // Matrix4x4 world = Matrix4x4.CreateRotationY(rotation) * Matrix4x4.CreateRotationX(rotation * 0.5f);
        // Matrix4x4 worldInverseTranspose = Matrix4x4.Transpose(
        //     Matrix4x4.Invert(world, out var worldInverse) ? worldInverse : Matrix4x4.Identity);
        //
        // Vector3 cameraPosition = new(0f, 0f, CameraDistance);
        // Matrix4x4 view = Matrix4x4.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.UnitY);
        // Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(
        //     MathF.PI / 3f, AspectRatio, 0.1f, 100f);
        //
        // FrameConstants.Value.ViewMatrix = view;
        // FrameConstants.Value.ProjectionMatrix = projection;
        // FrameConstants.Value.ViewProjectionMatrix = view * projection;
        // FrameConstants.Value.CameraPosition = cameraPosition;
        //
        // ObjectConstants[0].World = world;
        // ObjectConstants[0].WorldInverseTranspose = worldInverseTranspose;
    }
    
    // public void OnResized(uint width, uint height)
    // {
    //     _width = width;
    //     _height = height;
    // }
    
    public void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder
    {
        recorder.ClearColorTarget(Targets.BackBuffer, in _clearColor);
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
