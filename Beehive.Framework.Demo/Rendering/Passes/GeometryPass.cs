using System.Numerics;
using Beehive.Framework.Demo.Rendering.Inputs;
using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Rendering;
using Beehive.Framework.Rendering.Buffers;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using static Beehive.Framework.Demo.Rendering.Inputs.Vertex;

namespace Beehive.Framework.Demo.Rendering.Passes;

[RenderPass]
public partial class GeometryPass(IWindowSurface windowSurface) : IRenderPass, IGameUpdate
{
    private const float CameraDistance = 3f;
    private const float RotationSpeed = 0.8f;

    private float _aspectRatio;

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
        var frameSize = windowSurface.FrameSize;
        _aspectRatio = (float)frameSize.X / frameSize.Y;

        _cubeVertexBuffer = factory.CreateVertexBuffer(CubeVertices);
        _cubeIndexBuffer = factory.CreateIndexBuffer(CubeIndices);
    }

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        float rotation = (float)gameUpdateTime.Total * RotationSpeed;
        Vector3 cameraPosition = new(
            MathF.Sin(rotation) * CameraDistance,
            CameraDistance * 0.5f,
            MathF.Cos(rotation) * CameraDistance);

        Matrix4x4 view = Matrix4x4.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(
            MathF.PI / 3f, _aspectRatio, 0.1f, 100f);
        Matrix4x4 viewProjection = view * projection;

        if (!Matrix4x4.Invert(viewProjection, out Matrix4x4 inverseViewProjection))
            throw new InvalidOperationException("Failed to invert the view-projection matrix.");

        var constantsValue = FrameConstants.Value;
        constantsValue.ViewMatrix = view;
        constantsValue.ProjectionMatrix = projection;
        constantsValue.ViewProjectionMatrix = viewProjection;
        constantsValue.InverseViewProjectionMatrix = inverseViewProjection;
        constantsValue.CameraPosition = cameraPosition;
    }

    public void OnResized(uint width, uint height) => _aspectRatio = (float)width / height;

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
