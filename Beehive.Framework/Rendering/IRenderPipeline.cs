namespace Beehive.Framework.Rendering;

public interface IRenderPipeline : IDisposable
{
    void Initialize();
    
    void Execute();
    
    void Resize(uint width, uint height);
}
