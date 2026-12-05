using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Rendering;

namespace Beehive.Framework.Demo.Rendering.Passes;

/// <summary>Full-screen lighting pass; reconstructs world positions from the depth buffer.</summary>
[RenderPass]
public partial class LightPass : IRenderPass
{
    public void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder
    {
        recorder.SetPrimitiveTopology(PrimitiveTopology.TriangleList);
        recorder.DrawInstanced(3, 1, 0, 0);
    }
}
