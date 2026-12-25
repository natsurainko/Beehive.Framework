using Beehive.Framework.Demo.Components;
using Beehive.Framework.Generating.Rendering;

namespace Beehive.Framework.Demo.Rendering;

[RenderPipeline]
public partial class MyPipeline(CameraComponent camera, CubeComponent cube)
{
    partial void OnBeforeUpload()
    {
        var frameConstants = FrameConstants.Value;
        frameConstants.ViewMatrix = camera.View;
        frameConstants.ProjectionMatrix = camera.Projection;
        frameConstants.ViewProjectionMatrix = camera.ViewProjection;
        frameConstants.InverseViewProjectionMatrix = camera.InverseViewProjection;
        frameConstants.CameraPosition = camera.Position;

        var objectConstants = ObjectConstants[0u];
        objectConstants.World = cube.World;
        objectConstants.WorldInverseTranspose = cube.WorldInverseTranspose;
    }
}
