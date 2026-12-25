namespace Beehive.Framework.Graphics;

// Define graphics-related enums in this file.

/// <summary>
/// Identifies the graphics backend used by the window surface and render pipeline.
/// </summary>
public enum GraphicsBackend
{
    /// <summary>
    /// No backend is selected. Attempting to resolve a backend in this state throws an exception.
    /// </summary>
    None = 0,

    /// <summary>
    /// The OpenGL backend.
    /// </summary>
    OpenGL = 1,

    /// <summary>
    /// Reserved for Direct3D 11, which is not yet implemented.
    /// </summary>
    Direct3D11 = 2,

    /// <summary>
    /// The Direct3D 12 backend.
    /// </summary>
    Direct3D12 = 3,

    /// <summary>
    /// Reserved for Vulkan, which is not yet implemented.
    /// </summary>
    Vulkan = 4,
    
    /// <summary>
    /// The Metal backend.
    /// </summary>
    Metal = 5,
}

/// <summary>
/// Specifies how vertices are assembled into geometric primitives.
/// </summary>
public enum PrimitiveTopology
{
    PointList,
    LineList,
    LineStrip,
    TriangleList,
    TriangleStrip,
}
