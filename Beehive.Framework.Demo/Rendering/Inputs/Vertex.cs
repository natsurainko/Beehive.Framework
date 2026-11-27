using System.Numerics;
using System.Runtime.InteropServices;
using Beehive.Framework.Generating.Rendering;

namespace Beehive.Framework.Demo.Rendering.Inputs;

[InputLayout]
[StructLayout(LayoutKind.Sequential)]
public struct Vertex
{
    [InputSemantics(InputSemantics.Position)]
    public Vector3 Position;
    
    [InputSemantics(InputSemantics.Normal)]
    public Vector3 Normal;
    
    [InputSemantics(InputSemantics.TexCoord)]
    public Vector2 TexCoord;
}
