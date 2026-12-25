# 图形后端

[English](../src/Backends/README.md) | 简体中文

目前已经实现的后端包括 **Direct3D 12**、**OpenGL 4.6** 和 **Metal**。未来可能会考虑 Vulkan 后端，但近期没有支持计划。

后续我会优先维护 **Direct3D 12** 后端；当核心库引入需要后端实现的新功能时，也会先在 Direct3D 12 上得到支持。

> [!WARNING]
> **OpenGL 和 Metal 后端的代码几乎全部由 AI 创建，仍存在较多问题。请优先使用相对稳定的 Direct3D 12 实现；我们也会积极重新设计并重写这些代码。**

## 后端约定

1. 各后端创建 **BackBuffer** 时，在条件允许的情况下统一使用 `BGRA8Unorm` 格式。
2. 各后端都不应提供默认的深度缓冲，尤其是 OpenGL：开发者应始终使用自己创建的深度纹理。
3. OpenGL 中的 `ICommandRecorder` 是即时执行（immediate）的；OpenGL 本身并不存在命令录制这一概念，因此只能这样实现。

<!-- 新增的后端约定请在此处补充 -->
