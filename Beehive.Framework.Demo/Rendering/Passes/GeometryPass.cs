using Beehive.Framework.Rendering;
using Beehive.Framework.Generating.Rendering;
using Beehive.Framework.Graphics.Command;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Demo.Rendering.Passes;

[RenderPass]
public partial class GeometryPass : IRenderPass
{
    public void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder
    {
        
    }
}
