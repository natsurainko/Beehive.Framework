namespace Beehive.Framework.Graphics;

// 各种图形枚举类型应该在此文件中定义

/// <summary>
/// 图形后端枚举，窗口和渲染管线将根据指定的图形后端初始化
/// </summary>
public enum GraphicsBackend
{
    /// <summary>
    /// 未指定图形后端。这会导致
    /// <see cref="GraphicsBackendProviderFactory.GetBackendProvider"/>
    /// 抛出异常
    /// </summary>
    None = 0,

    /// <summary>
    /// OpenGL 图形后端
    /// </summary>
    OpenGL = 1,

    /// <summary>
    /// 暂不应该使用此值。Direct3D11 图形后端暂未实现。
    /// </summary>
    Direct3D11 = 2,

    /// <summary>
    /// Direct3D12 图形后端
    /// </summary>
    Direct3D12 = 3,

    /// <summary>
    /// 暂不应该使用此值。Vulkan 图形后端暂未实现。
    /// </summary>
    Vulkan = 4,
    
    /// <summary>
    /// Metal 图形后端
    /// </summary>
    Metal = 5,
}

/// <summary>
/// 基本图元拓扑方式的枚举类型
/// </summary>
public enum PrimitiveTopology
{
    PointList,
    LineList,
    LineStrip,
    TriangleList,
    TriangleStrip,
}
