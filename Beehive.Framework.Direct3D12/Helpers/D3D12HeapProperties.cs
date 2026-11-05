using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12HeapProperties
{
    public static HeapProperties Create(HeapType type = HeapType.Default, uint creationNodeMask = 1, uint visibleNodeMask = 1) => new()
    {
        Type = type,
        CPUPageProperty = CpuPageProperty.Unknown,
        MemoryPoolPreference = MemoryPool.Unknown,
        CreationNodeMask = creationNodeMask,
        VisibleNodeMask = visibleNodeMask
    };

    public static HeapProperties Custom(CpuPageProperty cpuPageProperty, MemoryPool memoryPoolPreference, uint creationNodeMask = 1, uint visibleNodeMask = 1) => new()
    {
        Type = HeapType.Custom,
        CPUPageProperty = cpuPageProperty,
        MemoryPoolPreference = memoryPoolPreference,
        CreationNodeMask = creationNodeMask,
        VisibleNodeMask = visibleNodeMask
    };

    public static bool IsCpuAccessible(in HeapProperties properties) => 
        properties.Type is HeapType.Upload or HeapType.Readback or HeapType.GpuUpload ||
        properties is { Type: HeapType.Custom, CPUPageProperty: CpuPageProperty.WriteCombine or CpuPageProperty.WriteBack };
}
