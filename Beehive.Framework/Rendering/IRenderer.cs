namespace Beehive.Framework.Rendering;

public interface IRenderer : IDisposable
{
    void Initialize();
    
    void Render();
}
