using System.Diagnostics.CodeAnalysis;
using Silk.NET.Windowing;

namespace Beehive.Framework.Demo;

/// <summary>
/// Registers Silk.NET's SDL windowing platform explicitly. Regular builds discover
/// it through the assembly-level <c>WindowPlatformAttribute</c>, but Native AOT trims
/// that reflection path, so the platform must be added by hand.
/// </summary>
internal static class SdlPlatformRegistration
{
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.NonPublicConstructors,
        "Silk.NET.Windowing.Sdl.SdlPlatform",
        "Silk.NET.Windowing.Sdl")]
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "SdlPlatform is preserved by the DynamicDependency attribute.")]
    [UnconditionalSuppressMessage("Trimming", "IL2072",
        Justification = "SdlPlatform is preserved by the DynamicDependency attribute.")]
    public static void Register()
    {
        // Referencing SdlWindowing keeps the backend assembly reachable for AOT.
        var platformType = typeof(Silk.NET.Windowing.Sdl.SdlWindowing).Assembly
            .GetType("Silk.NET.Windowing.Sdl.SdlPlatform");

        if (platformType is null) return;

        if (Window.Platforms.Any(platform => platform.GetType() == platformType))
            return;

        if (Activator.CreateInstance(platformType, nonPublic: true) is IWindowPlatform platform)
            Window.Add(platform);
    }
}
