using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.OpenGL.SourceGenerator.Emitters;

/// <summary>Shared texture creation helpers for the OpenGL pass and pipeline emitters.</summary>
internal static class GLTextureHelper
{
    public static string ResolveInternalFormat(TextureFormatModel format) => format switch
    {
        TextureFormatModel.R8G8B8A8_UNorm => "Silk.NET.OpenGL.InternalFormat.Rgba8",
        TextureFormatModel.R16G16B16A16_Float => "Silk.NET.OpenGL.InternalFormat.Rgba16f",
        TextureFormatModel.R32G32B32A32_Float => "Silk.NET.OpenGL.InternalFormat.Rgba32f",
        TextureFormatModel.R8_UNorm => "Silk.NET.OpenGL.InternalFormat.R8",
        TextureFormatModel.R16_Float => "Silk.NET.OpenGL.InternalFormat.R16f",
        TextureFormatModel.R32_Float => "Silk.NET.OpenGL.InternalFormat.R32f",
        TextureFormatModel.D32_Float => "Silk.NET.OpenGL.InternalFormat.DepthComponent32f",
        TextureFormatModel.D24_UNorm_S8_UInt => "Silk.NET.OpenGL.InternalFormat.Depth24Stencil8",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    public static string ResolveArraySize(TextureResourceModel textureModel) =>
        textureModel is Texture2DArrayResourceModel arrayTextureModel
            ? arrayTextureModel.ArraySize.ToString(CultureInfo.InvariantCulture)
            : "1";

    public static string ResolveIsArray(TextureResourceModel textureModel) =>
        textureModel is Texture2DArrayResourceModel ? "true" : "false";

    /// <summary>
    /// Whether a resize recreates the texture. Fixed-size textures and textures that
    /// keep explicit dimensions do not follow the frame size.
    /// </summary>
    public static bool ShouldResize(TextureResourceModel textureModel) =>
        textureModel.ResizeMode == ResizeModeModel.ResizeToFrame &&
        (textureModel.Width is null || textureModel.Height is null);
}
