using Silk.NET.Maths;

namespace Beehive.Framework.Rendering;

public interface IRenderPassContext : IDisposable
{
    void ClearColorAttachment(uint slot, ref readonly Vector4D<float> color);

    void ClearDepthAttachment(float depth);

    void ClearStencilAttachment(byte stencil);

    void ClearDepthStencilAttachment(float depth, byte stencil);
    
    void Draw();
    
    void DrawIndexed();
    
    void DrawIndirect();
    
    void Dispatch();
    
    void DispatchIndirect();

    void FillBuffer();
}
