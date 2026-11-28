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
    
    public static Vertex V(float px, float py, float pz, float nx, float ny, float nz, float u, float v) => new()
    {
        Position = new Vector3(px, py, pz),
        Normal = new Vector3(nx, ny, nz),
        TexCoord = new Vector2(u, v)
    };
}
