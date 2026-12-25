using Beehive.Framework.Graphics;
using Beehive.Framework.Graphics.Command;

namespace Beehive.Framework.Rendering;

public interface IRenderPass
{
    void Execute<TRecorder>(TRecorder recorder) where TRecorder : struct, ICommandRecorder;

    void OnInitialized(IGraphicsResourceFactory factory) {}
    
    void OnResized(uint width, uint height) { }
    
    void OnDisposed() {}
}
