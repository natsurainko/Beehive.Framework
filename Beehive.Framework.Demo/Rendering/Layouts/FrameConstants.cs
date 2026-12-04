using System.Numerics;
using Beehive.Framework.Generating.Rendering;

namespace Beehive.Framework.Demo.Rendering.Layouts;

[BufferLayout]
public abstract partial class FrameConstants
{
    public abstract Matrix4x4 ViewMatrix { get; set; }
    
    public abstract Matrix4x4 ProjectionMatrix { get; set; }
    
    public abstract Matrix4x4 ViewProjectionMatrix { get; set; }

    public abstract Matrix4x4 InverseViewProjectionMatrix { get; set; }

    public abstract Vector3 CameraPosition { get; set; }
}
