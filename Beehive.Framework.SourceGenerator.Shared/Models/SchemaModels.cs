using System.ComponentModel;
using System.Globalization;
using System.Xml.Serialization;

// ReSharper disable InconsistentNaming
#pragma warning disable CS8618
#pragma warning disable CS9264

namespace Beehive.Framework.SourceGenerator.Shared.Models;

#region Enumerations

/// <summary>Texture formats supported by the schema.</summary>
public enum TextureFormatModel
{
    [XmlEnum("R8G8B8A8_UNorm")]     R8G8B8A8_UNorm,
    [XmlEnum("R16G16B16A16_Float")] R16G16B16A16_Float,
    [XmlEnum("R32G32B32A32_Float")] R32G32B32A32_Float,
    [XmlEnum("R8_UNorm")]           R8_UNorm,
    [XmlEnum("R16_Float")]          R16_Float,
    [XmlEnum("R32_Float")]          R32_Float,
    [XmlEnum("D32_Float")]          D32_Float,
    [XmlEnum("D24_UNorm_S8_UInt")]  D24_UNorm_S8_UInt,
}

/// <summary>Resize behavior of a texture resource.</summary>
public enum ResizeModeModel
{
    [XmlEnum("ResizeToFrame")] ResizeToFrame,
    [XmlEnum("NoResize")]      NoResize,
}

/// <summary>Render pass kind.</summary>
public enum RenderPassKindModel
{
    [XmlEnum("Common")]   Common,
    [XmlEnum("Graphics")] Graphics,
    [XmlEnum("Compute")]  Compute,
}

/// <summary>Unordered access view access mode.</summary>
public enum UavAccessModel
{
    [XmlEnum("Read")]      Read,
    [XmlEnum("Write")]     Write,
    [XmlEnum("ReadWrite")] ReadWrite,
}

/// <summary>Sampler filtering mode.</summary>
public enum SamplerFilterModel
{
    [XmlEnum("MinMagMipPoint")]                        MinMagMipPoint,
    [XmlEnum("MinMagPointMipLinear")]                  MinMagPointMipLinear,
    [XmlEnum("MinPointMagLinearMipPoint")]             MinPointMagLinearMipPoint,
    [XmlEnum("MinPointMagMipLinear")]                  MinPointMagMipLinear,
    [XmlEnum("MinLinearMagMipPoint")]                  MinLinearMagMipPoint,
    [XmlEnum("MinLinearMagPointMipLinear")]            MinLinearMagPointMipLinear,
    [XmlEnum("MinMagLinearMipPoint")]                  MinMagLinearMipPoint,
    [XmlEnum("MinMagMipLinear")]                       MinMagMipLinear,
    [XmlEnum("Anisotropic")]                           Anisotropic,
    [XmlEnum("ComparisonMinMagMipPoint")]              ComparisonMinMagMipPoint,
    [XmlEnum("ComparisonMinMagPointMipLinear")]        ComparisonMinMagPointMipLinear,
    [XmlEnum("ComparisonMinPointMagLinearMipPoint")]   ComparisonMinPointMagLinearMipPoint,
    [XmlEnum("ComparisonMinPointMagMipLinear")]        ComparisonMinPointMagMipLinear,
    [XmlEnum("ComparisonMinLinearMagMipPoint")]        ComparisonMinLinearMagMipPoint,
    [XmlEnum("ComparisonMinLinearMagPointMipLinear")]  ComparisonMinLinearMagPointMipLinear,
    [XmlEnum("ComparisonMinMagLinearMipPoint")]        ComparisonMinMagLinearMipPoint,
    [XmlEnum("ComparisonMinMagMipLinear")]             ComparisonMinMagMipLinear,
    [XmlEnum("ComparisonAnisotropic")]                 ComparisonAnisotropic,
}

/// <summary>Texture coordinate addressing mode.</summary>
public enum TextureAddressModeModel
{
    [XmlEnum("Wrap")]       Wrap,
    [XmlEnum("Mirror")]     Mirror,
    [XmlEnum("Clamp")]      Clamp,
    [XmlEnum("Border")]     Border,
    [XmlEnum("MirrorOnce")] MirrorOnce,
}

/// <summary>Sampler comparison function.</summary>
public enum ComparisonFuncModel
{
    [XmlEnum("Never")]        Never,
    [XmlEnum("Less")]         Less,
    [XmlEnum("Equal")]        Equal,
    [XmlEnum("LessEqual")]    LessEqual,
    [XmlEnum("Greater")]      Greater,
    [XmlEnum("NotEqual")]     NotEqual,
    [XmlEnum("GreaterEqual")] GreaterEqual,
    [XmlEnum("Always")]       Always,
}

/// <summary>Static sampler border color.</summary>
public enum SamplerBorderColorModel
{
    [XmlEnum("TransparentBlack")] TransparentBlack,
    [XmlEnum("OpaqueBlack")]      OpaqueBlack,
    [XmlEnum("OpaqueWhite")]      OpaqueWhite,
}

#endregion

#region RenderPipeline root

/// <summary>Root element of a RenderPipeline document.</summary>
[XmlRoot("RenderPipeline", Namespace = "https://natsurainko.github.io/beehive.framework/rendering/schema")]
public sealed class RenderPipelineModel
{
    /// <summary>Fully-qualified CLR type of the pipeline.</summary>
    [XmlAttribute("Class")]
    public string Class { get; set; }

    /// <summary>Global resource declarations.</summary>
    [XmlElement("RenderPipeline.Resources", Order = 0)]
    public PipelineResourcesModel Resources { get; set; }

    /// <summary>Pass instances and explicit ordering constraints.</summary>
    [XmlElement("RenderPipeline.Passes", Order = 1)]
    public PipelinePassesModel Passes { get; set; } = new();

    /// <summary>Back-buffer resource that is presented to the swap chain.</summary>
    [XmlElement("RenderPipeline.Present", Order = 2)]
    public PipelinePresentModel? Present { get; set; }
}

/// <summary>Global resource collection of a pipeline.</summary>
/// <remarks>
/// Resources keep their document order. The XSD requires the single <c>BackBuffer</c>
/// to appear before the other resources.
/// </remarks>
public sealed class PipelineResourcesModel
{
    /// <summary>Resources in document order.</summary>
    [XmlElement("BackBuffer", typeof(BackBufferResourceModel))]
    [XmlElement("Texture2D", typeof(Texture2DResourceModel))]
    [XmlElement("Texture2DArray", typeof(Texture2DArrayResourceModel))]
    [XmlElement("ConstantBuffer", typeof(ConstantBufferResourceModel))]
    [XmlElement("StructuredBuffer", typeof(StructuredBufferResourceModel))]
    [XmlElement("RWStructuredBuffer", typeof(RWStructuredBufferResourceModel))]
    public List<RenderResourceModel> Items { get; set; } = [];

    /// <summary>The single back-buffer resource.</summary>
    [XmlIgnore]
    public BackBufferResourceModel BackBuffer => Items.OfType<BackBufferResourceModel>().First();

    /// <summary>Texture2D resources.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DResourceModel> Textures => Items.OfType<Texture2DResourceModel>();

    /// <summary>Texture2DArray resources.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DArrayResourceModel> TextureArrays => Items.OfType<Texture2DArrayResourceModel>();

    /// <summary>Constant buffer resources.</summary>
    [XmlIgnore]
    public IEnumerable<ConstantBufferResourceModel> ConstantBuffers => Items.OfType<ConstantBufferResourceModel>();

    /// <summary>CPU-uploaded structured buffer resources.</summary>
    [XmlIgnore]
    public IEnumerable<StructuredBufferResourceModel> StructuredBuffers => Items.OfType<StructuredBufferResourceModel>();

    /// <summary>GPU-written structured buffer resources.</summary>
    [XmlIgnore]
    public IEnumerable<RWStructuredBufferResourceModel> RWStructuredBuffers => Items.OfType<RWStructuredBufferResourceModel>();
}

/// <summary>Pass collection of a pipeline.</summary>
public sealed class PipelinePassesModel
{
    /// <summary>Pass instances in evaluation order.</summary>
    [XmlElement("RenderPass")]
    public List<RenderPassInstanceModel> RenderPasses { get; set; } = [];
}

/// <summary>A pass instance: a definition reference plus pipeline-local bindings and dependencies.</summary>
public sealed class RenderPassInstanceModel
{
    /// <summary>Binding table of this pass instance.</summary>
    [XmlElement("RenderPass.Bindings", Order = 0)]
    public RenderPassBindingsModel Bindings { get; set; } = new();

    /// <summary>Explicit ordering constraints of this pass instance.</summary>
    [XmlElement("RenderPass.Dependencies", Order = 1)]
    public RenderPassDependenciesModel Dependencies { get; set; } = new();

    /// <summary>Pipeline-local pass instance identifier.</summary>
    [XmlAttribute("Id")]
    public string Id { get; set; }

    /// <summary>Relative URI of the RenderPass definition file.</summary>
    [XmlAttribute("Definition")]
    public string Definition { get; set; }
}

/// <summary>Binding table of a pass instance.</summary>
public sealed class RenderPassBindingsModel
{
    /// <summary>Resource bindings.</summary>
    [XmlElement("ResourceBinding")]
    public List<ResourceBindingModel> ResourceBindings { get; set; } = [];
}

/// <summary>A single resource binding.</summary>
/// <remarks>
/// Exactly one of <see cref="Resource"/> or <see cref="SourcePass"/> + <see cref="Output"/> applies.
/// The constraint is enforced by a semantic validator (XSD 1.0 cannot express it).
/// </remarks>
public sealed class ResourceBindingModel
{
    /// <summary>Binding name declared by the pass parameter.</summary>
    [XmlAttribute("Name")]
    public string Name { get; set; }

    /// <summary>Pipeline resource identifier.</summary>
    [XmlAttribute("Resource")]
    public string? Resource { get; set; }

    /// <summary>Pipeline pass identifier of an output source.</summary>
    [XmlAttribute("SourcePass")]
    public string? SourcePass { get; set; }

    /// <summary>Output name inside the source pass.</summary>
    [XmlAttribute("Output")]
    public string? Output { get; set; }
}

/// <summary>Explicit ordering constraints of a pass instance.</summary>
public sealed class RenderPassDependenciesModel
{
    /// <summary>Prerequisite pass instances.</summary>
    [XmlElement("PassDependency")]
    public List<PassDependencyModel> PassDependencies { get; set; } = [];
}

/// <summary>A single pass dependency.</summary>
public sealed class PassDependencyModel
{
    /// <summary>Identifier of the prerequisite pass instance.</summary>
    [XmlAttribute("Pass")]
    public string Pass { get; set; }
}

/// <summary>Present (swap-chain) attachment of a pipeline.</summary>
public sealed class PipelinePresentModel
{
    /// <summary>Identifier of the back-buffer resource to present.</summary>
    [XmlAttribute("Resource")]
    public string Resource { get; set; }
}

#endregion

#region Resource declarations

/// <summary>A pipeline resource declaration.</summary>
public abstract class RenderResourceModel
{
    /// <summary>Resource identifier.</summary>
    [XmlAttribute("Id")]
    public string Id { get; set; }
}

/// <summary>A back-buffer resource declaration.</summary>
public sealed class BackBufferResourceModel : RenderResourceModel
{
}

/// <summary>Shared declaration attributes of 2D texture resources.</summary>
public abstract class TextureResourceModel : RenderResourceModel
{
    /// <summary>Texture format.</summary>
    [XmlAttribute("Format")]
    public TextureFormatModel Format { get; set; }

    /// <summary>Resize behavior; defaults to <see cref="ResizeModeModel.ResizeToFrame"/>.</summary>
    [XmlAttribute("ResizeMode")]
    [DefaultValue(ResizeModeModel.ResizeToFrame)]
    public ResizeModeModel ResizeMode { get; set; } = ResizeModeModel.ResizeToFrame;

    /// <summary>Width in pixels.</summary>
    [XmlIgnore]
    public int? Width { get; set; }

    [XmlAttribute("Width")]
    public string? WidthValue
    {
        get => Width?.ToString(CultureInfo.InvariantCulture);
        set => Width = string.IsNullOrWhiteSpace(value) ? null : int.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <summary>Height in pixels.</summary>
    [XmlIgnore]
    public int? Height { get; set; }

    [XmlAttribute("Height")]
    public string? HeightValue
    {
        get => Height?.ToString(CultureInfo.InvariantCulture);
        set => Height = string.IsNullOrWhiteSpace(value) ? null : int.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <summary>Optional clear color with exactly 4 components.</summary>
    [XmlIgnore]
    public float[]? OptimizeClearColor
    {
        get => field;
        set => field = value is null or { Length: 4 }
            ? value
            : throw new ArgumentException("OptimizeClearColor must contain exactly 4 floats.", nameof(value));
    }

    [XmlAttribute("OptimizeClearColor")]
    public string? OptimizeClearColorValue
    {
        get => OptimizeClearColor is null
            ? null
            : string.Join(" ", OptimizeClearColor.Select(item => item.ToString(CultureInfo.InvariantCulture)));
        set => OptimizeClearColor = string.IsNullOrWhiteSpace(value)
            ? null
            :
            [
                .. value!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Select(item => float.Parse(item, CultureInfo.InvariantCulture))
            ];
    }

    /// <summary>Optional clear depth in [0, 1].</summary>
    [XmlIgnore]
    public float? OptimizeClearDepth
    {
        get => field;
        set => field = value is null or (>= 0f and <= 1f)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "OptimizeClearDepth must be in [0, 1].");
    }

    [XmlAttribute("OptimizeClearDepth")]
    public string? OptimizeClearDepthValue
    {
        get => OptimizeClearDepth?.ToString(CultureInfo.InvariantCulture);
        set => OptimizeClearDepth = string.IsNullOrWhiteSpace(value) ? null : float.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <summary>Optional clear stencil value.</summary>
    [XmlIgnore]
    public byte? OptimizeClearStencil { get; set; }

    [XmlAttribute("OptimizeClearStencil")]
    public string? OptimizeClearStencilValue
    {
        get => OptimizeClearStencil?.ToString(CultureInfo.InvariantCulture);
        set => OptimizeClearStencil = string.IsNullOrWhiteSpace(value) ? null : byte.Parse(value, CultureInfo.InvariantCulture);
    }
}

/// <summary>A Texture2D resource declaration.</summary>
public sealed class Texture2DResourceModel : TextureResourceModel
{
}

/// <summary>A Texture2DArray resource declaration.</summary>
public sealed class Texture2DArrayResourceModel : TextureResourceModel
{
    /// <summary>Number of array slices; must be at least 1.</summary>
    [XmlAttribute("ArraySize")]
    public uint ArraySize
    {
        get => field;
        set => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "ArraySize must be >= 1.");
    }
}

/// <summary>A constant buffer resource declaration.</summary>
public sealed class ConstantBufferResourceModel : RenderResourceModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class
    {
        get => field;
        set => field = !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("Class must be a non-empty token.", nameof(value));
    }
}

/// <summary>A structured buffer resource declaration.</summary>
public sealed class StructuredBufferResourceModel : RenderResourceModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class
    {
        get => field;
        set => field = !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("Class must be a non-empty token.", nameof(value));
    }

    /// <summary>Number of elements; must be at least 1.</summary>
    [XmlAttribute("Count")]
    public uint Count
    {
        get => field;
        set => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Count must be >= 1.");
    }
}

/// <summary>A read-write structured buffer resource declaration.</summary>
public sealed class RWStructuredBufferResourceModel : RenderResourceModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class
    {
        get => field;
        set => field = !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("Class must be a non-empty token.", nameof(value));
    }

    /// <summary>Number of elements; must be at least 1.</summary>
    [XmlAttribute("Count")]
    public uint Count
    {
        get => field;
        set => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Count must be >= 1.");
    }
}

/// <summary>A static sampler resource declaration.</summary>
public sealed class StaticSamplerResourceModel : RenderResourceModel
{
    /// <summary>Filtering mode; defaults to <see cref="SamplerFilterModel.MinMagMipLinear"/>.</summary>
    [XmlAttribute("Filter")]
    [DefaultValue(SamplerFilterModel.MinMagMipLinear)]
    public SamplerFilterModel Filter { get; set; } = SamplerFilterModel.MinMagMipLinear;

    /// <summary>Address mode for the U coordinate; defaults to <see cref="TextureAddressModeModel.Clamp"/>.</summary>
    [XmlAttribute("AddressU")]
    [DefaultValue(TextureAddressModeModel.Clamp)]
    public TextureAddressModeModel AddressU { get; set; } = TextureAddressModeModel.Clamp;

    /// <summary>Address mode for the V coordinate; defaults to <see cref="TextureAddressModeModel.Clamp"/>.</summary>
    [XmlAttribute("AddressV")]
    [DefaultValue(TextureAddressModeModel.Clamp)]
    public TextureAddressModeModel AddressV { get; set; } = TextureAddressModeModel.Clamp;

    /// <summary>Address mode for the W coordinate; defaults to <see cref="TextureAddressModeModel.Clamp"/>.</summary>
    [XmlAttribute("AddressW")]
    [DefaultValue(TextureAddressModeModel.Clamp)]
    public TextureAddressModeModel AddressW { get; set; } = TextureAddressModeModel.Clamp;

    /// <summary>Offset applied to the calculated mipmap level; defaults to 0.</summary>
    [XmlAttribute("MipLODBias")]
    [DefaultValue(0f)]
    public float MipLODBias { get; set; }

    /// <summary>Maximum anisotropy in [1, 16]; defaults to 16.</summary>
    [XmlAttribute("MaxAnisotropy")]
    [DefaultValue(16u)]
    public uint MaxAnisotropy { get; set; } = 16;

    /// <summary>Comparison function; defaults to <see cref="ComparisonFuncModel.Always"/>.</summary>
    [XmlAttribute("ComparisonFunc")]
    [DefaultValue(ComparisonFuncModel.Always)]
    public ComparisonFuncModel ComparisonFunc { get; set; } = ComparisonFuncModel.Always;

    /// <summary>Border color; defaults to <see cref="SamplerBorderColorModel.TransparentBlack"/>.</summary>
    [XmlAttribute("BorderColor")]
    [DefaultValue(SamplerBorderColorModel.TransparentBlack)]
    public SamplerBorderColorModel BorderColor { get; set; } = SamplerBorderColorModel.TransparentBlack;

    /// <summary>Minimum mipmap LOD; defaults to 0.</summary>
    [XmlAttribute("MinLOD")]
    [DefaultValue(0f)]
    public float MinLOD { get; set; }

    /// <summary>Maximum mipmap LOD; defaults to <see cref="float.MaxValue"/>.</summary>
    [XmlAttribute("MaxLOD")]
    [DefaultValue(float.MaxValue)]
    public float MaxLOD { get; set; } = float.MaxValue;
}

#endregion

#region RenderPass root

/// <summary>Root element of a RenderPass definition document.</summary>
[XmlRoot("RenderPass", Namespace = "https://natsurainko.github.io/beehive.framework/rendering/schema")]
public sealed class RenderPassModel
{
    /// <summary>Pass input declarations.</summary>
    [XmlElement("RenderPass.Parameters", Order = 0)]
    public RenderPassParametersModel Parameters { get; set; } = new();

    /// <summary>Pass-local resource declarations.</summary>
    [XmlElement("RenderPass.Resources", Order = 1)]
    public RenderPassResourcesModel Resources { get; set; } = new();

    /// <summary>Vertex input layout.</summary>
    [XmlElement("RenderPass.InputLayout", Order = 2)]
    public RenderPassInputLayoutModel? InputLayout { get; set; }

    /// <summary>Shader pipeline.</summary>
    [XmlElement("RenderPass.Shaders", Order = 3)]
    public RenderPassShadersModel Shaders { get; set; } = new();

    /// <summary>Render targets.</summary>
    [XmlElement("RenderPass.Targets", Order = 4)]
    public RenderPassTargetsModel Targets { get; set; } = new();

    /// <summary>Exported outputs.</summary>
    [XmlElement("RenderPass.Outputs", Order = 5)]
    public RenderPassOutputsModel Outputs { get; set; } = new();

    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class
    {
        get => field;
        set => field = !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("Class must be a non-empty token.", nameof(value));
    }

    /// <summary>Pass kind; defaults to <see cref="RenderPassKindModel.Common"/>.</summary>
    [XmlAttribute("Type")]
    [DefaultValue(RenderPassKindModel.Common)]
    public RenderPassKindModel Type { get; set; } = RenderPassKindModel.Common;
}

/// <summary>Input parameters of a render pass.</summary>
/// <remarks>
/// Parameters keep their document order, so the single <c>BackBuffer</c> may appear
/// at any position in the XSD choice and is serialized where it was declared.
/// </remarks>
public sealed class RenderPassParametersModel
{
    /// <summary>Parameters in document order.</summary>
    [XmlElement("BackBuffer", typeof(BackBufferParameterModel))]
    [XmlElement("Texture2D", typeof(Texture2DParameterModel))]
    [XmlElement("Texture2DArray", typeof(Texture2DArrayParameterModel))]
    [XmlElement("ConstantBuffer", typeof(ConstantBufferParameterModel))]
    [XmlElement("StructuredBuffer", typeof(StructuredBufferParameterModel))]
    [XmlElement("RWStructuredBuffer", typeof(RWStructuredBufferParameterModel))]
    public List<ParameterModel> Items { get; set; } = [];

    /// <summary>The single back-buffer parameter, if declared.</summary>
    [XmlIgnore]
    public BackBufferParameterModel? BackBuffer => Items.OfType<BackBufferParameterModel>().FirstOrDefault();

    /// <summary>Texture2D parameters.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DParameterModel> Textures => Items.OfType<Texture2DParameterModel>();

    /// <summary>Texture2DArray parameters.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DArrayParameterModel> TextureArrays => Items.OfType<Texture2DArrayParameterModel>();

    /// <summary>Constant buffer parameters.</summary>
    [XmlIgnore]
    public IEnumerable<ConstantBufferParameterModel> ConstantBuffers => Items.OfType<ConstantBufferParameterModel>();

    /// <summary>CPU-uploaded structured buffer parameters.</summary>
    [XmlIgnore]
    public IEnumerable<StructuredBufferParameterModel> StructuredBuffers => Items.OfType<StructuredBufferParameterModel>();

    /// <summary>GPU-written structured buffer parameters.</summary>
    [XmlIgnore]
    public IEnumerable<RWStructuredBufferParameterModel> RWStructuredBuffers => Items.OfType<RWStructuredBufferParameterModel>();
}

/// <summary>A generic named parameter.</summary>
public class ParameterModel
{
    /// <summary>Parameter name.</summary>
    [XmlAttribute("Name")]
    public string Name { get; set; }
}

/// <summary>The back-buffer parameter.</summary>
public sealed class BackBufferParameterModel : ParameterModel;

/// <summary>A Texture2D parameter.</summary>
public sealed class Texture2DParameterModel : ParameterModel
{
    /// <summary>Declared texture format; resolves the HLSL shader resource element type.</summary>
    [XmlIgnore]
    public TextureFormatModel? Format { get; set; }

    [XmlAttribute("Format")]
    public string? FormatValue
    {
        get => Format?.ToString();
        set => Format = string.IsNullOrWhiteSpace(value)
            ? null
            : (TextureFormatModel)Enum.Parse(typeof(TextureFormatModel), value!);
    }
}

/// <summary>A Texture2DArray parameter.</summary>
public sealed class Texture2DArrayParameterModel : ParameterModel
{
    /// <summary>Declared texture format; resolves the HLSL shader resource element type.</summary>
    [XmlIgnore]
    public TextureFormatModel? Format { get; set; }

    [XmlAttribute("Format")]
    public string? FormatValue
    {
        get => Format?.ToString();
        set => Format = string.IsNullOrWhiteSpace(value)
            ? null
            : (TextureFormatModel)Enum.Parse(typeof(TextureFormatModel), value!);
    }
}

/// <summary>A constant buffer parameter.</summary>
public sealed class ConstantBufferParameterModel : ParameterModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class { get; set; }
}

/// <summary>A CPU-uploaded structured buffer parameter.</summary>
public sealed class StructuredBufferParameterModel : ParameterModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class { get; set; }
}

/// <summary>A GPU-written structured buffer parameter.</summary>
public sealed class RWStructuredBufferParameterModel : ParameterModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class { get; set; }
}

/// <summary>Local resource declarations of a render pass.</summary>
/// <remarks>
/// BackBuffer and ConstantBuffer are excluded by the XSD. Static samplers are
/// declared locally and referenced by <see cref="SamplerBindingModel"/>.
/// Resources keep their document order, so sampler register indices follow the
/// order of declaration among static samplers.
/// </remarks>
public sealed class RenderPassResourcesModel
{
    /// <summary>Resources in document order.</summary>
    [XmlElement("Texture2D", typeof(Texture2DResourceModel))]
    [XmlElement("Texture2DArray", typeof(Texture2DArrayResourceModel))]
    [XmlElement("StaticSampler", typeof(StaticSamplerResourceModel))]
    public List<RenderResourceModel> Items { get; set; } = [];

    /// <summary>Texture2D resources.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DResourceModel> Textures => Items.OfType<Texture2DResourceModel>();

    /// <summary>Texture2DArray resources.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DArrayResourceModel> TextureArrays => Items.OfType<Texture2DArrayResourceModel>();

    /// <summary>Static sampler resources.</summary>
    [XmlIgnore]
    public IEnumerable<StaticSamplerResourceModel> StaticSamplers => Items.OfType<StaticSamplerResourceModel>();
}

/// <summary>Vertex input layout descriptor.</summary>
public sealed class RenderPassInputLayoutModel
{
    /// <summary>Fully-qualified CLR type name.</summary>
    [XmlAttribute("Class")]
    public string Class { get; set; }
}

/// <summary>Shader stage kind.</summary>
public enum ShaderStage
{
    Vertex,
    Pixel,
    Compute
}

/// <summary>A shader stage of a render pass.</summary>
public abstract class ShaderStageModel
{
    /// <summary>Shader source (path or identifier).</summary>
    [XmlAttribute("Source")]
    public string Source { get; set; }

    /// <summary>Entry-point name.</summary>
    [XmlAttribute("EntryPoint")]
    public string EntryPoint { get; set; }

    /// <summary>Resource bindings of this stage.</summary>
    /// <remarks>
    /// Serialized by each derived stage with its stage-specific element name.
    /// <see cref="XmlIgnoreAttribute"/> is required here; otherwise the serializer
    /// rejects the derived override for having different custom attributes.
    /// </remarks>
    [XmlIgnore]
    public abstract ShaderBindingsModel? Bindings { get; set; }

    /// <summary>Stage kind.</summary>
    [XmlIgnore]
    public abstract ShaderStage Stage { get; }
}

/// <summary>Shader pipeline of a render pass.</summary>
/// <remarks>
/// Exactly one of the following applies: <see cref="VertexShader"/> + optional
/// <see cref="PixelShader"/>, standalone <see cref="PixelShader"/>, or <see cref="ComputeShader"/>.
/// The constraint is enforced by a semantic validator.
/// </remarks>
public sealed class RenderPassShadersModel
{
    /// <summary>Shader stages in document order.</summary>
    [XmlElement("VertexShader", typeof(VertexShaderModel))]
    [XmlElement("PixelShader", typeof(PixelShaderModel))]
    [XmlElement("ComputeShader", typeof(ComputeShaderModel))]
    public List<ShaderStageModel> Items { get; set; } = [];

    /// <summary>Vertex shader stage.</summary>
    [XmlIgnore]
    public VertexShaderModel? VertexShader => Items.OfType<VertexShaderModel>().FirstOrDefault();

    /// <summary>Pixel shader stage.</summary>
    [XmlIgnore]
    public PixelShaderModel? PixelShader => Items.OfType<PixelShaderModel>().FirstOrDefault();

    /// <summary>Compute shader stage.</summary>
    [XmlIgnore]
    public ComputeShaderModel? ComputeShader => Items.OfType<ComputeShaderModel>().FirstOrDefault();
}

/// <summary>Vertex shader stage.</summary>
public sealed class VertexShaderModel : ShaderStageModel
{
    /// <summary>Resource bindings of this stage.</summary>
    [XmlElement("VertexShader.Bindings")]
    public override ShaderBindingsModel? Bindings { get; set; }

    /// <inheritdoc />
    public override ShaderStage Stage => ShaderStage.Vertex;
}

/// <summary>Pixel shader stage.</summary>
public sealed class PixelShaderModel : ShaderStageModel
{
    /// <summary>Resource bindings of this stage.</summary>
    [XmlElement("PixelShader.Bindings")]
    public override ShaderBindingsModel? Bindings { get; set; }

    /// <inheritdoc />
    public override ShaderStage Stage => ShaderStage.Pixel;
}

/// <summary>Compute shader stage.</summary>
public sealed class ComputeShaderModel : ShaderStageModel
{
    /// <summary>Resource bindings of this stage.</summary>
    [XmlElement("ComputeShader.Bindings")]
    public override ShaderBindingsModel? Bindings { get; set; }

    /// <inheritdoc />
    public override ShaderStage Stage => ShaderStage.Compute;
}

public enum ShaderBindingType
{
    ConstantBuffer,
    ShaderResource,
    UnorderedAccess,
    Sampler
}

/// <summary>Resource bindings of a single shader stage.</summary>
public sealed class ShaderBindingsModel
{
    /// <summary>Ordered binding entries.</summary>
    [XmlElement("ConstantBufferBinding", typeof(ConstantBufferBindingModel))]
    [XmlElement("ShaderResourceBinding", typeof(ShaderResourceBindingModel))]
    [XmlElement("UnorderedAccessBinding", typeof(UnorderedAccessBindingModel))]
    [XmlElement("SamplerBinding", typeof(SamplerBindingModel))]
    public List<ShaderBindingModel> Items { get; set; } = [];
}

/// <summary>A shader resource binding.</summary>
public abstract class ShaderBindingModel
{
    /// <summary>Binding name declared by the shader.</summary>
    [XmlAttribute("Name")]
    public string Name { get; set; }

    /// <summary>Resource identifier.</summary>
    [XmlAttribute("Resource")]
    public string Resource { get; set; }
    
    /// <summary>Binding type.</summary>
    [XmlIgnore]
    public abstract ShaderBindingType BindingType { get; }
}

/// <summary>A constant buffer binding.</summary>
public sealed class ConstantBufferBindingModel : ShaderBindingModel
{
    public override ShaderBindingType BindingType => ShaderBindingType.ConstantBuffer;
}

/// <summary>A shader resource binding.</summary>
public sealed class ShaderResourceBindingModel : ShaderBindingModel
{
    public override ShaderBindingType BindingType => ShaderBindingType.ShaderResource;
}

/// <summary>An unordered access binding.</summary>
public sealed class UnorderedAccessBindingModel : ShaderBindingModel
{
    /// <summary>Access mode; defaults to <see cref="UavAccessModel.ReadWrite"/>.</summary>
    [XmlAttribute("Access")]
    [DefaultValue(UavAccessModel.ReadWrite)]
    public UavAccessModel Access { get; set; } = UavAccessModel.ReadWrite;
    
    public override ShaderBindingType BindingType => ShaderBindingType.UnorderedAccess;
}

/// <summary>A static sampler binding referencing a pass-local StaticSampler resource.</summary>
public sealed class SamplerBindingModel : ShaderBindingModel
{
    public override ShaderBindingType BindingType => ShaderBindingType.Sampler;
}

/// <summary>A render target of a render pass.</summary>
public abstract class RenderTargetModel
{
    /// <summary>Resource identifier.</summary>
    [XmlAttribute("Resource")]
    public string Resource { get; set; }
}

/// <summary>Render targets of a render pass.</summary>
/// <remarks>
/// Targets keep their document order. The emitters order color targets before
/// the depth-stencil target when assigning target-handle indexes.
/// </remarks>
public sealed class RenderPassTargetsModel
{
    /// <summary>Render targets in document order.</summary>
    [XmlElement("ColorTarget", typeof(ColorTargetModel))]
    [XmlElement("DepthStencilTarget", typeof(DepthStencilTargetModel))]
    public List<RenderTargetModel> Items { get; set; } = [];

    /// <summary>Color targets in document order.</summary>
    [XmlIgnore]
    public IEnumerable<ColorTargetModel> ColorTargets => Items.OfType<ColorTargetModel>();

    /// <summary>The single depth-stencil target, if any.</summary>
    [XmlIgnore]
    public DepthStencilTargetModel? DepthStencilTarget => Items.OfType<DepthStencilTargetModel>().FirstOrDefault();

    /// <summary>Total number of render targets.</summary>
    [XmlIgnore]
    public int Count => Items.Count;
}

/// <summary>A color target.</summary>
public sealed class ColorTargetModel : RenderTargetModel
{
    /// <summary>Optional clear color with exactly 4 components.</summary>
    [XmlIgnore]
    public float[]? ClearColor
    {
        get => field;
        set => field = value is null or { Length: 4 }
            ? value
            : throw new ArgumentException("ClearColor must contain exactly 4 floats.", nameof(value));
    }

    [XmlAttribute("ClearColor")]
    public string? ClearColorValue
    {
        get => ClearColor is null
            ? null
            : string.Join(" ", ClearColor.Select(item => item.ToString(CultureInfo.InvariantCulture)));
        set => ClearColor = string.IsNullOrWhiteSpace(value)
            ? null
            :
            [
                .. value!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Select(item => float.Parse(item, CultureInfo.InvariantCulture))
            ];
    }
}

/// <summary>A depth-stencil target.</summary>
public sealed class DepthStencilTargetModel : RenderTargetModel
{
    /// <summary>Clear depth in [0, 1].</summary>
    [XmlIgnore]
    public float? ClearDepth
    {
        get => field;
        set => field = value is null or (>= 0f and <= 1f)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "ClearDepth must be in [0, 1].");
    }

    [XmlAttribute("ClearDepth")]
    public string? ClearDepthValue
    {
        get => ClearDepth?.ToString(CultureInfo.InvariantCulture);
        set => ClearDepth = string.IsNullOrWhiteSpace(value) ? null : float.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <summary>Clear stencil value.</summary>
    [XmlIgnore]
    public byte? ClearStencil { get; set; }

    [XmlAttribute("ClearStencil")]
    public string? ClearStencilValue
    {
        get => ClearStencil?.ToString(CultureInfo.InvariantCulture);
        set => ClearStencil = string.IsNullOrWhiteSpace(value) ? null : byte.Parse(value, CultureInfo.InvariantCulture);
    }
}

/// <summary>Exported outputs of a render pass.</summary>
/// <remarks>
/// Outputs keep their document order.
/// </remarks>
public sealed class RenderPassOutputsModel
{
    /// <summary>Outputs in document order.</summary>
    [XmlElement("Texture2D", typeof(Texture2DOutputModel))]
    [XmlElement("BackBuffer", typeof(BackBufferOutputModel))]
    [XmlElement("StructuredBuffer", typeof(StructuredBufferOutputModel))]
    public List<OutputModel> Items { get; set; } = [];

    /// <summary>Texture2D outputs.</summary>
    [XmlIgnore]
    public IEnumerable<Texture2DOutputModel> Textures => Items.OfType<Texture2DOutputModel>();

    /// <summary>BackBuffer outputs.</summary>
    [XmlIgnore]
    public IEnumerable<BackBufferOutputModel> BackBuffers => Items.OfType<BackBufferOutputModel>();

    /// <summary>Structured buffer outputs.</summary>
    [XmlIgnore]
    public IEnumerable<StructuredBufferOutputModel> StructuredBuffers => Items.OfType<StructuredBufferOutputModel>();
}

/// <summary>An exported output.</summary>
public class OutputModel
{
    /// <summary>Output name visible to downstream passes.</summary>
    [XmlAttribute("Name")]
    public string Name { get; set; }

    /// <summary>Resource identifier.</summary>
    [XmlAttribute("Resource")]
    public string Resource { get; set; }
}

/// <summary>A Texture2D output.</summary>
public sealed class Texture2DOutputModel : OutputModel
{
}

/// <summary>A BackBuffer output.</summary>
public sealed class BackBufferOutputModel : OutputModel
{
}

/// <summary>A structured buffer output.</summary>
public sealed class StructuredBufferOutputModel : OutputModel
{
}

#endregion
