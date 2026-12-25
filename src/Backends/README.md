# Graphics Backends

English | [简体中文](../../documentation/Backends_README_zh.md)

The currently implemented backends are **Direct3D 12**, **OpenGL 4.6**, and **Metal**. A Vulkan backend may be considered in the future, but is not planned for the near term.

I will generally prioritize maintaining the **Direct3D 12** backend; when new core features need backend support, it will be the first to receive it.

> [!WARNING]
> **The OpenGL and Metal backend implementations were almost entirely created by AI and still have many issues. Please prefer the more stable Direct3D 12 implementation. We are actively working to redesign and rewrite these implementations.**

## Conventions

1. All graphics backends use the `BGRA8Unorm` format for the **BackBuffer** whenever possible.
2. No graphics backend should provide a default depth buffer — especially OpenGL. Developers should always use their own depth textures.
3. `ICommandRecorder` executes immediately on OpenGL. OpenGL has no real equivalent to command recording, so this is the only way to implement it.

<!-- Add other conventions here -->
