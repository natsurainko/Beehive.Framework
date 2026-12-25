namespace Beehive.Framework.SourceGenerator.Shared.Graph;

/// <summary>Usage of a resource declared by a render pass.</summary>
[Flags]
public enum ResourceUsageFlags
{
    None = 0,
    ShaderResource = 1 << 0,
    UnorderedAccess = 1 << 1,
    RenderTarget = 1 << 2,
    DepthStencil = 1 << 3,
    Present = 1 << 4
}
