using System.Numerics;
using Beehive.Framework.Generating.Rendering;

namespace Beehive.Framework.Demo.Rendering.Layouts;

[BufferLayout]
public abstract partial class ObjectConstants
{
    public abstract Matrix4x4 World { get; set; }
    
    public abstract Matrix4x4 WorldInverseTranspose { get; set; }
}
