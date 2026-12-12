using Beehive.Framework.Runtime;

namespace Beehive.Framework.Rendering;

public interface IRenderer : IDisposable, IGameUpdate
{
    void Initialize();
    
    void Render();
}
