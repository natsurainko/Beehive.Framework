using Beehive.Framework.Rendering;
using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Runtime;
using Silk.NET.Maths;

namespace Beehive.Framework.Demo.Rendering.Passes;

[RenderPass]
public partial class PresentPass : IRenderPass, IGameUpdate
{
    private Vector4D<float> _clearColor = new(1f, 0f, 0f, 1f);
    private const double offset = Math.PI * 2.0 / 3.0;
    
    public void Update(in GameUpdateTime gameUpdateTime)
    {
        // double phase = gameUpdateTime.Total * 0.8;
        // _clearColor.X = (float)(0.5 + 0.5 * Math.Sin(phase));
        // _clearColor.Y = (float)(0.5 + 0.5 * Math.Sin(phase + offset));
        // _clearColor.Z = (float)(0.5 + 0.5 * Math.Sin(phase + offset * 2.0));
    }
    
    public void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder
    {
        // recorder.ClearColorTarget(Targets.BackBuffer, in _clearColor);
        recorder.SetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        recorder.DrawInstanced(3, 1, 0, 0);
    }
}
