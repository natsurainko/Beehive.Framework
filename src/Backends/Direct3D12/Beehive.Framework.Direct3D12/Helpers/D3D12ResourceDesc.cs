using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12ResourceDesc
{
    public static ResourceDesc Create(ResourceDimension dimension, ulong alignment, ulong width, uint height,
        ushort depthOrArraySize, ushort mipLevels, Format format, uint sampleCount, uint sampleQuality,
        TextureLayout layout, ResourceFlags flags)
        => new()
        {
            Dimension = dimension,
            Alignment = alignment,
            Width = width,
            Height = height,
            DepthOrArraySize = depthOrArraySize,
            MipLevels = mipLevels,
            Format = format,
            SampleDesc = new SampleDesc { Count = sampleCount, Quality = sampleQuality },
            Layout = layout,
            Flags = flags
        };

    public static ResourceDesc Buffer(ulong width, ResourceFlags flags = ResourceFlags.None, ulong alignment = 0)
        => Create(ResourceDimension.Buffer, alignment, width, 1, 1, 1,
            Format.FormatUnknown, 1, 0, TextureLayout.LayoutRowMajor, flags);

    public static ResourceDesc Buffer(in ResourceAllocationInfo allocationInfo, ResourceFlags flags = ResourceFlags.None)
        => Buffer(allocationInfo.SizeInBytes, flags, allocationInfo.Alignment);

    public static ResourceDesc Tex1D(Format format, ulong width, ushort arraySize = 1, ushort mipLevels = 0,
        ResourceFlags flags = ResourceFlags.None, TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0)
        => Create(ResourceDimension.Texture1D, alignment, width, 1, arraySize, mipLevels,
            format, 1, 0, layout, flags);

    public static ResourceDesc Tex2D(Format format, ulong width, uint height, ushort arraySize = 1, ushort mipLevels = 0,
        uint sampleCount = 1, uint sampleQuality = 0, ResourceFlags flags = ResourceFlags.None,
        TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0)
        => Create(ResourceDimension.Texture2D, alignment, width, height, arraySize, mipLevels,
            format, sampleCount, sampleQuality, layout, flags);

    public static ResourceDesc Tex3D(Format format, ulong width, uint height, ushort depth, ushort mipLevels = 0,
        ResourceFlags flags = ResourceFlags.None, TextureLayout layout = TextureLayout.LayoutUnknown, ulong alignment = 0)
        => Create(ResourceDimension.Texture3D, alignment, width, height, depth, mipLevels,
            format, 1, 0, layout, flags);
}
