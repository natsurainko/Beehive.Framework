using Beehive.Framework.Runtime;

namespace Beehive.Framework.Rendering;

public interface IRenderPipeline : IDisposable, IGameUpdate
{
    void Initialize();
    
    void Execute();
    
    void Resize(uint width, uint height);
}
