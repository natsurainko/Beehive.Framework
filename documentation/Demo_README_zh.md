# Beehive.Framework.Demo

[English](../examples/Beehive.Framework.Demo/README.md) | 简体中文

该 Demo 演示了如何使用同一份 C# 与 HLSL 代码构建多后端、跨平台的应用程序：通过 MSBuild 属性 `DemoBackend` 选择 **Direct3D 12**、**OpenGL 4.6** 或 **Metal** 后端，Demo 源码无需修改，由各后端对应的源代码生成器生成对应的渲染管线与 Pass 实现。

## 预览

| Windows 11 x64<br>Direct3D 12 | macOS 26.7.3 x64<br>Metal | Ubuntu 26.04 (WSL2) x64<br>OpenGL 4.6 |
|:---:|:---:|:---:|
| <img src="images/demo_d3d12.png" alt="Direct3D 12 预览" width="360" style="max-width:100%; height:auto;"> | <img src="images/demo_metal.png" alt="Metal 预览" width="360" style="max-width:100%; height:auto;"> | <img src="images/demo_opengl.png" alt="OpenGL 预览" width="360" style="max-width:100%; height:auto;"> |

## 描述

- `MyPipeline.pipeline.xml` 定义了整条渲染管线的资源与 Pass 图：
  - 管线资源包括 `BackBuffer`、G-buffer 纹理 `NormalTexture`、帧常量缓冲 `FrameConstants` 以及结构化缓冲 `ObjectConstants`。
  - 渲染流程由 `GeometryPass` 和 `LightPass` 两个 Pass 组成。
- `GeometryPass.pass.xml` 与 `LightPass.pass.xml` 分别描述两个 Pass 的参数、资源、着色器、渲染目标和绑定。编译时会根据这些 XML 生成对应的 C# 管线/Pass 类型，并与手写的 `GeometryPass.cs`、`LightPass.cs` 合并为 partial class，由 C# 代码负责记录具体的绘制命令。
- `GeometryPass` 绘制一个旋转的立方体，将世界空间法线和深度输出到 G-buffer；`LightPass` 用全屏三角形采样深度与法线，重建世界坐标后计算简单的 Lambert 光照，并输出到 `BackBuffer`。
- `CameraComponent` 和 `CubeComponent` 作为 `IGameUpdate` 组件分别更新相机矩阵和立方体的旋转；`MyPipeline.OnBeforeUpload()` 在每个渲染帧上传前将组件数据写入 `FrameConstants` 与 `ObjectConstants`。
- HLSL 着色器通过 `GenerateHlslLayoutsTask` 生成与 C# 布局一致的 `Shaders/Generated/*.hlsli` 头文件，再由各后端的 MSBuild 任务编译为对应后端的着色器格式（DXIL / GLSL / MSL）。

## 运行

从仓库根目录执行，使用 `DemoBackend` 属性选择后端（默认为 `Direct3D12`）：

```sh
dotnet run --project examples/Beehive.Framework.Demo -p:DemoBackend=Direct3D12
dotnet run --project examples/Beehive.Framework.Demo -p:DemoBackend=OpenGL
dotnet run --project examples/Beehive.Framework.Demo -p:DemoBackend=Metal
```

构建前需要安装 Vulkan SDK 以编译着色器；Metal 后端要求 macOS 15 及以上。Demo 的 csproj 已按目标平台配置了对应的 SDL3 原生运行时包。
