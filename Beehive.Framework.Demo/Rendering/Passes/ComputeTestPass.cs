using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics.Command;
using Beehive.Framework.Rendering;

namespace Beehive.Framework.Demo.Rendering.Passes;

/// <summary>
/// Compile-time verification pass for compute programs and structured buffers.
/// It is intentionally not part of the demo pipeline.
/// </summary>
[RenderPass]
public partial class ComputeTestPass : IRenderPass
{
    public void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder
        => recorder.Dispatch(1, 1, 1);
}
