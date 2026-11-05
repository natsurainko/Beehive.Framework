namespace Beehive.Framework.Rendering;

public interface IRenderPass
{
    void Execute(IRenderPassContext context);
}
