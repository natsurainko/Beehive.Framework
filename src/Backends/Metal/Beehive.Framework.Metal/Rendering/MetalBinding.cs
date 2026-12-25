namespace Beehive.Framework.Metal.Rendering;

public enum MetalRegister
{
    CBV,
    SRV,
    UAV,
    SMP
}

/// <summary>A pass-wide HLSL register mapped to a stage-specific Metal slot by shader reflection.</summary>
public readonly record struct MetalBinding(MetalRegister Type, int Slot, object? Resource);
