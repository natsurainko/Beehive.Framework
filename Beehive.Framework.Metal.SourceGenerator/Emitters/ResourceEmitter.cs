using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Metal.SourceGenerator.Emitters;

internal static class ResourceEmitter
{
    public static string Identifier(this ResourceReference reference) => reference.IsParameter
        ? $"this.{reference.Name}" : $"this.{reference.Name.ToFieldName()}";

    public static string TypeName(this ResourceReference reference)
    {
        static string Buffer(string kind, string className)
        {
            string type = className.GetQualifiedTypeName();
            return $"Metal{kind}Buffer<{type}.Metal, {type}.Layout>";
        }

        return ((object?)reference.Parameter ?? reference.Resource) switch
        {
            ConstantBufferParameterModel p => Buffer("Constant", p.Class),
            ConstantBufferResourceModel r => Buffer("Constant", r.Class),
            StructuredBufferParameterModel p => Buffer("Structured", p.Class),
            StructuredBufferResourceModel r => Buffer("Structured", r.Class),
            RWStructuredBufferParameterModel p => $"MetalRWStructuredBuffer<{p.Class.GetQualifiedTypeName()}.Layout>",
            RWStructuredBufferResourceModel r => $"MetalRWStructuredBuffer<{r.Class.GetQualifiedTypeName()}.Layout>",
            StaticSamplerResourceModel => "MetalSampler",
            _ => "MetalTexture"
        };
    }

    public static string Texture(TextureResourceModel texture, string device, string usage)
    {
        string format = texture.Format switch
        {
            TextureFormatModel.R8G8B8A8_UNorm => "RGBA8Unorm",
            TextureFormatModel.R16G16B16A16_Float => "RGBA16Float",
            TextureFormatModel.R32G32B32A32_Float => "RGBA32Float",
            TextureFormatModel.R8_UNorm => "R8Unorm",
            TextureFormatModel.R16_Float => "R16Float",
            TextureFormatModel.R32_Float => "R32Float",
            TextureFormatModel.D32_Float => "Depth32Float",
            // D24S8 is not portable across Mac GPUs. Use float depth with the same stencil width.
            TextureFormatModel.D24_UNorm_S8_UInt => "Depth32Float_Stencil8",
            _ => throw new ArgumentOutOfRangeException(nameof(texture.Format))
        };
        uint length = texture is Texture2DArrayResourceModel array ? array.ArraySize : 0;
        return $"new MetalTexture({device}, {Dimension(texture.Width, "size.X")}, {Dimension(texture.Height, "size.Y")}, " +
               $"MTLPixelFormat.{format}, {usage}, {length}u)";
    }

    public static string Usage(ResourceUsageFlags usage)
    {
        List<string> flags = [];
        if ((usage & (ResourceUsageFlags.RenderTarget | ResourceUsageFlags.DepthStencil | ResourceUsageFlags.Present)) != 0)
            flags.Add("MTLTextureUsage.RenderTarget");
        if ((usage & (ResourceUsageFlags.ShaderResource | ResourceUsageFlags.UnorderedAccess)) != 0)
            flags.Add("MTLTextureUsage.ShaderRead");
        if ((usage & ResourceUsageFlags.UnorderedAccess) != 0) flags.Add("MTLTextureUsage.ShaderWrite");
        return flags.Count == 0 ? "MTLTextureUsage.ShaderRead" : string.Join(" | ", flags);
    }

    public static IEnumerable<string> Resize(IEnumerable<RenderResourceModel> resources)
    {
        foreach (var texture in resources.OfType<TextureResourceModel>())
        {
            if (texture.ResizeMode != ResizeModeModel.ResizeToFrame || (texture.Width.HasValue && texture.Height.HasValue)) continue;
            yield return $"this.{texture.Id.ToFieldName()}.Resize({Dimension(texture.Width, "width")}, {Dimension(texture.Height, "height")});";
        }
    }

    private static string Dimension(int? value, string fallback) => value?.ToString(CultureInfo.InvariantCulture) ?? fallback;
    public static string Float(float value) => value switch
    {
        float.MaxValue => "float.MaxValue",
        float.MinValue => "float.MinValue",
        _ => value.ToString("R", CultureInfo.InvariantCulture) + "F"
    };

    public static string Sampler(StaticSamplerResourceModel model)
    {
        // The schema lists each Min/Mag/Mip combination in that bit order, followed by anisotropic.
        int mode = (int)model.Filter % 9;
        bool comparison = (int)model.Filter >= (int)SamplerFilterModel.ComparisonMinMagMipPoint;
        string Filter(int mask) => (mode == 8 || (mode & mask) != 0) ? "Linear" : "Nearest";
        string compare = comparison ? model.ComparisonFunc.ToString() : "Never";
        return $"new MetalSampler(device, MTLSamplerMinMagFilter.{Filter(4)}, MTLSamplerMinMagFilter.{Filter(2)}, " +
               $"MTLSamplerMipFilter.{Filter(1)}, {Address(model.AddressU)}, {Address(model.AddressV)}, {Address(model.AddressW)}, " +
               $"MTLSamplerBorderColor.{model.BorderColor}, MTLCompareFunction.{compare}, {(mode == 8 ? model.MaxAnisotropy : 1u)}u, " +
               $"{Float(model.MinLOD)}, {Float(model.MaxLOD)})";
    }

    private static string Address(TextureAddressModeModel mode) => mode switch
    {
        TextureAddressModeModel.Wrap => "MTLSamplerAddressMode.Repeat",
        TextureAddressModeModel.Mirror => "MTLSamplerAddressMode.MirrorRepeat",
        TextureAddressModeModel.Clamp => "MTLSamplerAddressMode.ClampToEdge",
        TextureAddressModeModel.Border => "MTLSamplerAddressMode.ClampToBorderColor",
        TextureAddressModeModel.MirrorOnce => "MTLSamplerAddressMode.MirrorClampToEdge",
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
}
