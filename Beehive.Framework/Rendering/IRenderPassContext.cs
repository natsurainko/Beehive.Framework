using Silk.NET.Maths;

namespace Beehive.Framework.Rendering;

public interface IRenderPassContext : IDisposable
{
    void ClearColorTarget(uint slot,in Vector4D<float> color);

    void ClearDepthTarget(uint slot, float depth);

    void ClearStencilTarget(uint slot, byte stencil);

    void ClearDepthStencilTarget(uint slot, float depth, byte stencil);
    
    void Draw();
    
    void DrawIndexed();
    
    void DrawIndirect();
    
    void Dispatch();
    
    void DispatchIndirect();

    void FillBuffer();
}
