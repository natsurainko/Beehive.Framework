namespace Beehive.Framework.BuildTasks;

// Source-linked into BuildTasks so the MSL binding allocator and runtime agree
// without loading the Metal runtime assembly in the build host.
internal static class MetalShaderAbi
{
    internal const uint VertexBufferSlot = 6;
    internal const uint MaxBufferBindings = 31;
    internal const uint MaxVertexAttributes = 31;
    internal const uint MslVersion = 20100;
}
