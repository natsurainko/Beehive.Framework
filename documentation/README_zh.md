# Beehive.Framework

[English](../README.md) | 简体中文

**Beehive.Framework** 是一个面向现代 .NET 的轻量级跨平台桌面游戏开发框架，提供统一的[渲染管线定义](../schema.xsd)和轻量的游戏对象封装。借助其渲染管线描述与源代码生成器，开发者可以以极低的开销编写可编程渲染管线，同时原生支持各平台的图形 API（目前支持 **Direct3D 12**、**OpenGL 4.6** 和 **Metal**），无需运行时转译层，并且对 **Native AOT** 友好。

Beehive.Framework 使用源代码生成器为不同图形后端生成对应的渲染管线与 Pass 实现，用户代码无需接触后端的具体细节。*但需要说明的是，各后端的实现只尽可能保持行为一致，并不保证 100% 的行为和功能细节完全相同。*

> [!WARNING]
> **本项目仍处于早期阶段**，大量 API 尚待确定或需要重新设计，随时可能发生调整。
>
> 项目中的部分模块使用了 AI 辅助开发，主要集中在 **BuildTasks 生成流程**、**OpenGL 后端** 和 **Metal 后端**。这些模块的主要目的是进行初期可行性验证，其中的代码实现仍存在不少问题；我会在后续逐步审查并重写它们。核心库以及 **Direct3D 12** 后端则几乎全部由我本人设计和实现。

## 开发

**前置要求**

- [Vulkan SDK](https://vulkan.lunarg.com/)（包含 `dxc`、`spirv-cross` 等工具）
- .NET 10 SDK 与 .NET 11 SDK
- 支持 .NET 10 及以上版本和 `.slnx` 解决方案的 JetBrains Rider / Visual Studio
- Native AOT 发布需要对应平台的本地编译工具链

### 构建核心库

只要安装了 .NET SDK，核心库本身即可在任意桌面平台构建，不依赖特定平台的原生 SDK。

### 构建 Demo 或开发你自己的项目

- 将 HLSL 着色器编译到目标图形后端需要 [Vulkan SDK](https://vulkan.lunarg.com/)（提供 `dxc`、`spirv-cross` 等工具）。
- 请务必在着色器代码中包含 `GenerateHlslLayoutsTask` 生成的布局与绑定头文件（`Shaders/Generated/` 下的 `BufferLayouts.hlsli`、`InputLayouts.hlsli` 和 `Bindings/*.Bindings.hlsli`），否则会出现绑定或布局不一致的问题。
- 请务必在应用项目中引用与目标平台匹配的 **SDL3-CS 原生运行时包**（`SDL3-CS.Windows`、`SDL3-CS.Linux` 或 `SDL3-CS.MacOS`），否则运行时将无法找到 SDL3 原生库。RID 为空的 `net10.0` 目标可以同时引用三个包；使用 `-r` 发布时则只需保留对应平台的包。

更多说明可参考 [Demo 示例](../examples/Beehive.Framework.Demo) 与 [Metal 后端说明](../src/Backends/Metal/Beehive.Framework.Metal/README.md)。

## 贡献

欢迎对本项目感兴趣的开发者参与贡献——我们非常需要帮助！

1. [Fork 本项目](https://github.com/natsurainko/Beehive.Framework/fork)
2. 创建新的分支并在其上工作
3. 提交 Pull Request
4. 维护者 Review 后合并进主分支

> [!IMPORTANT]
> 我们允许在一定程度上使用 AI 辅助完成重复性工作，但不接受完全由 AI 主导的代码提交。请确保 PR 中的代码经过开发者本人的斟酌和设计，并具备一定的可读性与合理动机。
>
> 此外，在合并代码前请保持沟通，我们可能会就实现细节展开较多讨论。

## 许可证

本项目基于 [MIT](../LICENSE) 许可证开源。
