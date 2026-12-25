using Beehive.Framework.Direct3D12.Rendering;
using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Graphics.Descriptor;

public record D3D12ResourceDescriptor
(
    D3D12GraphicsResource Resource,
    CpuDescriptorHandle CpuHandle,
    GpuDescriptorHandle? GpuHandle,
    DescriptorHeapType HeapType
);
