using Silk.NET.Core.Native;

namespace Beehive.Framework.Direct3D12.Graphics;

public class D3D12GraphicsDeviceOptions
{
    public bool EnableDebugLayer { get; set; } = false;
    
    public bool ForceSoftwareAdapter { get; set; } = false;

    public D3DFeatureLevel MinimumFeatureLevel { get; set; } = D3DFeatureLevel.Level120;
}
