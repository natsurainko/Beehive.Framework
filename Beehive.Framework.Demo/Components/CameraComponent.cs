using System.Numerics;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;

namespace Beehive.Framework.Demo.Components;

public sealed class CameraComponent(IWindowSurface windowSurface) : IGameUpdate
{
    private const float CameraDistance = 3f;
    private const float FieldOfView = MathF.PI / 3f;
    private const float NearPlane = 0.1f;
    private const float FarPlane = 100f;

    public Vector3 Position { get; private set; } = new(0f, CameraDistance * 0.5f, CameraDistance);

    public Matrix4x4 View { get; private set; } = Matrix4x4.Identity;

    public Matrix4x4 Projection { get; private set; } = Matrix4x4.Identity;

    public Matrix4x4 ViewProjection { get; private set; } = Matrix4x4.Identity;

    public Matrix4x4 InverseViewProjection { get; private set; } = Matrix4x4.Identity;

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        var frameSize = windowSurface.FrameSize;
        float aspectRatio = frameSize.Y > 0 ? (float)frameSize.X / frameSize.Y : 1f;

        View = Matrix4x4.CreateLookAt(Position, Vector3.Zero, Vector3.UnitY);
        Projection = Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspectRatio, NearPlane, FarPlane);
        ViewProjection = View * Projection;

        if (!Matrix4x4.Invert(ViewProjection, out var inverseViewProjection))
            throw new InvalidOperationException("Failed to invert the view-projection matrix.");

        InverseViewProjection = inverseViewProjection;
    }
}
