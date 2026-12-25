using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Graph;

/// <summary>Kind of a resource declared by a render pass.</summary>
public enum ResourceKind
{
    BackBuffer,
    Texture2D,
    Texture2DArray,
    ConstantBuffer,
    StructuredBuffer,
    RWStructuredBuffer,
    StaticSampler
}

/// <summary>Source declaration kind of a resource reference.</summary>
public enum ResourceReferenceSource
{
    Parameter,
    Resource
}

/// <summary>
/// A resolved resource reference: the declaration behind a schema reference value
/// (<c>@Name</c>, <c>@Id</c> or <c>@Resource</c>).
/// </summary>
/// <remarks>
/// Backends map <see cref="Kind"/> to their own generated type: C# emitters to a
/// generated member type and identifier, HLSL emitters to an HLSL resource type.
/// </remarks>
public sealed class ResourceReference
{
    private ResourceReference(
        ResourceReferenceSource source,
        ResourceKind kind,
        string name,
        ParameterModel? parameter,
        RenderResourceModel? resource)
    {
        Source = source;
        Kind = kind;
        Name = name;
        Parameter = parameter;
        Resource = resource;
    }

    /// <summary>Whether the reference points at a parameter or a pass-local resource.</summary>
    public ResourceReferenceSource Source { get; }

    /// <summary>Semantic kind of the referenced declaration.</summary>
    public ResourceKind Kind { get; }

    public bool IsParameter => Source == ResourceReferenceSource.Parameter;

    public bool IsResource => Source == ResourceReferenceSource.Resource;

    /// <summary>Reference name as written in the schema.</summary>
    public string Name { get; }

    public ParameterModel? Parameter { get; }

    public RenderResourceModel? Resource { get; }

    /// <summary>The declaration as the requested type, if it matches.</summary>
    public T? As<T>() where T : class => (Parameter as T) ?? (Resource as T);

    public static ResourceReference FromParameter(ParameterModel parameter) =>
        new(ResourceReferenceSource.Parameter, GetKind(parameter), parameter.Name, parameter, null);

    public static ResourceReference FromResource(RenderResourceModel resource) =>
        new(ResourceReferenceSource.Resource, GetKind(resource), resource.Id, null, resource);

    public static ResourceKind GetKind(ParameterModel parameter) => parameter switch
    {
        BackBufferParameterModel => ResourceKind.BackBuffer,
        Texture2DParameterModel => ResourceKind.Texture2D,
        Texture2DArrayParameterModel => ResourceKind.Texture2DArray,
        ConstantBufferParameterModel => ResourceKind.ConstantBuffer,
        StructuredBufferParameterModel => ResourceKind.StructuredBuffer,
        RWStructuredBufferParameterModel => ResourceKind.RWStructuredBuffer,
        _ => throw new ArgumentOutOfRangeException(nameof(parameter), parameter, "Unknown parameter model.")
    };

    public static ResourceKind GetKind(RenderResourceModel resource) => resource switch
    {
        BackBufferResourceModel => ResourceKind.BackBuffer,
        Texture2DResourceModel => ResourceKind.Texture2D,
        Texture2DArrayResourceModel => ResourceKind.Texture2DArray,
        ConstantBufferResourceModel => ResourceKind.ConstantBuffer,
        StructuredBufferResourceModel => ResourceKind.StructuredBuffer,
        RWStructuredBufferResourceModel => ResourceKind.RWStructuredBuffer,
        StaticSamplerResourceModel => ResourceKind.StaticSampler,
        _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, "Unknown resource model.")
    };

    /// <summary>
    /// Builds the pass-wide lookup. The XSD key <c>PassResourceKey</c> guarantees
    /// that parameter names and resource ids are unique across both collections.
    /// </summary>
    public static IReadOnlyDictionary<string, ResourceReference> BuildLookup(RenderPassModel model)
    {
        Dictionary<string, ResourceReference> lookup = new(StringComparer.Ordinal);

        foreach (var parameter in model.Parameters.Items)
            lookup.Add(parameter.Name, FromParameter(parameter));

        foreach (var resource in model.Resources.Items)
            lookup.Add(resource.Id, FromResource(resource));

        return lookup;
    }
}
