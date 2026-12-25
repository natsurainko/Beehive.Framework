using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Helpers;

internal static class TextureEmitterHelper
{
    public static string FormatFloat(float value) => value switch
    {
        float.MaxValue => "float.MaxValue",
        float.MinValue => "float.MinValue",
        _ => value.ToString("R", CultureInfo.InvariantCulture) + "F"
    };

    public static bool IsDepthFormat(TextureFormatModel format) =>
        format is TextureFormatModel.D32_Float or TextureFormatModel.D24_UNorm_S8_UInt;

    /// <summary>
    /// Builds the optimized clear value expression from the schema's OptimizeClear* hints,
    /// or <see langword="null"/> when no hint applies to the texture format.
    /// </summary>
    public static string? ResolveOptimizeClearValue(TextureResourceModel textureModel)
    {
        if (IsDepthFormat(textureModel.Format))
        {
            if (textureModel.OptimizeClearDepth is null && textureModel.OptimizeClearStencil is null)
                return null;

            string depth = FormatFloat(textureModel.OptimizeClearDepth ?? 1f);
            string stencil = (textureModel.OptimizeClearStencil ?? 0).ToString(CultureInfo.InvariantCulture);

            return $"D3D12ClearValue.DepthStencil(description.ClearFormat, depth: {depth}, stencil: {stencil})";
        }

        if (textureModel.OptimizeClearColor is { Length: 4 } color)
            return "D3D12ClearValue.Color(description.ClearFormat, " + string.Join(", ", color.Select(FormatFloat)) + ")";

        return null;
    }

    public static bool ShouldResizeTexture(TextureResourceModel textureModel)
    {
        if (textureModel.ResizeMode != ResizeModeModel.ResizeToFrame)
            return false;

        // Explicit dimensions do not follow the frame size.
        return textureModel.Width is null || textureModel.Height is null;
    }
}
