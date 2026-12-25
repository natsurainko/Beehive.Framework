using System.Numerics;
using Beehive.Framework.Runtime;

namespace Beehive.Framework.Demo.Components;

public sealed class CubeComponent : IGameUpdate
{
    private const float RotationSpeed = 0.8f;

    public Matrix4x4 World { get; private set; } = Matrix4x4.Identity;

    public Matrix4x4 WorldInverseTranspose { get; private set; } = Matrix4x4.Identity;

    public void Update(in GameUpdateTime gameUpdateTime)
    {
        float rotation = (float)gameUpdateTime.Total * RotationSpeed;
        World = Matrix4x4.CreateRotationY(rotation);

        if (!Matrix4x4.Invert(World, out var inverseWorld))
            throw new InvalidOperationException("Failed to invert the cube world matrix.");

        WorldInverseTranspose = Matrix4x4.Transpose(inverseWorld);
    }
}
