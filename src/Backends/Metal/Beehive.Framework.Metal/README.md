# Metal 后端

从仓库根目录运行 Demo：

```sh
dotnet run --project Beehive.Framework.Demo -p:DemoBackend=Metal --disable-build-servers
```

Metal 后端要求 macOS 15+，不要求 `net10.0-macos` 工作负载。请保留 `Nrk.SourceGenerator.Common` 子模块；Common 生成器和 BuildTasks 需要支持 C# 15 的 SDK（如 .NET 11 SDK），应用目标为 `net10.0`。

## 着色器构建

`CompileMetalPassShadersTask` 使用 [DXC](https://github.com/microsoft/DirectXShaderCompiler) 保留 HLSL 缓冲区布局并生成 SPIR-V，再用 SPIRV-Cross 生成 MSL 与反射。构建将 `.msl` 和 `.msl.xml` 嵌入应用程序集；运行时由系统 Metal 编译 MSL，不需要安装构建工具。

构建需要与 .NET SDK 架构匹配的 `libspirv-cross-c-shared.dylib`（macOS Vulkan SDK 提供）。默认检查 `$VULKAN_SDK/lib`、Apple Silicon 的 `/opt/homebrew/lib` 和 `/usr/local/lib`。可用 `-p:MetalSpirvCrossLibrary=/absolute/path/to/libspirv-cross-c-shared.dylib` 指定库，或用 `-p:PassShadersDxcPath=/path/to/dxc` 指定 DXC。

产物保存在 `$(IntermediateOutputPath)Shaders/Metal/`。用 `-p:MetalPrecompiledDirectory=/absolute/path/to/shaders` 可以跳过着色器转换，直接嵌入同一次构建生成的 `.msl` 和对应的 `.msl.xml`。修改 HLSL、XML 或布局后应重新生成产物；不要把预编译目录设在项目的清理输出目录内。

## 运行时绑定

构建按 HLSL 语义连接顶点与片元阶段，并为每一阶段独立分配 buffer、texture 和 sampler 槽。支持 `space0` 的独立资源和槽位 6 的单路交错顶点流。`Texture2DArray` 是一个纹理资源，不是描述符数组。暂不支持查询结构化缓冲区长度或使用静态采样器的 `LodBias`。

Demo 的 `GeometryPass` 输出法线和深度，`LightPass` 采样它们并绘制到当前 Drawable。深度在首次被读取前通过 GPU blit 复制到 `R32Float`；D24S8 使用 `Depth32Float_Stencil8` 作为跨 GPU 替代。`ComputeTestPass` 会生成代码及着色器，但现有 Demo 管线未引用它。

## Intel Mac Native AOT

```sh
dotnet publish Beehive.Framework.Demo -c Release -r osx-x64 -p:DemoBackend=Metal
./Beehive.Framework.Demo/bin/Release/net10.0/osx-x64/publish/Beehive.Framework.Demo.Metal
```

保留发布目录中的 SDL2 动态库。若出现绑定错误，请对照同次构建生成的 `*.msl.xml` 和 `Shaders/Generated/Bindings/*.Bindings.hlsli` 中实际声明的寄存器。
