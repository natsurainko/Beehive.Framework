using System.Collections.Immutable;
using System.Globalization;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis;

namespace Beehive.Framework.OpenGL.SourceGenerator.Emitters;

/// <summary>
/// Texture unit, image unit, sampler and storage-buffer bindings produced by the
/// OpenGL shader build task. spirv-cross combines texture/sampler pairs into single
/// GLSL sampler uniforms and gives separate t#/u# storage buffers and images
/// potentially colliding binding points, so only the build step knows the final
/// assignments.
/// </summary>
public sealed class GLBindingMap
{
    public string PassClass { get; }

    public ImmutableArray<CombinedSamplerBinding> Samplers { get; }

    public ImmutableArray<StorageBufferBinding> Buffers { get; }

    public ImmutableArray<ImageBinding> Images { get; }

    private GLBindingMap(
        string passClass,
        ImmutableArray<CombinedSamplerBinding> samplers,
        ImmutableArray<StorageBufferBinding> buffers,
        ImmutableArray<ImageBinding> images)
    {
        PassClass = passClass;
        Samplers = samplers;
        Buffers = buffers;
        Images = images;
    }

    public static GLBindingMap? TryParse(AdditionalText file, CancellationToken cancellationToken)
    {
        var text = file.GetText(cancellationToken);
        if (text is null) return null;

        string? passClass = null;
        var samplers = ImmutableArray.CreateBuilder<CombinedSamplerBinding>();
        var buffers = ImmutableArray.CreateBuilder<StorageBufferBinding>();
        var images = ImmutableArray.CreateBuilder<ImageBinding>();

        foreach (var textLine in text.Lines)
        {
            string line = textLine.ToString().Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split('|');
            if (parts.Length >= 2 && parts[0] == "pass")
            {
                passClass = parts[1].Trim();
                continue;
            }

            if (parts.Length >= 3 && parts[0] == "buffer")
            {
                string resource = parts[2].Trim();
                if (resource.Length > 0 &&
                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bufferUnit))
                {
                    buffers.Add(new StorageBufferBinding(bufferUnit, resource));
                }

                continue;
            }

            if (parts.Length >= 4 && parts[0] == "image")
            {
                string resource = parts[2].Trim();
                if (resource.Length > 0 &&
                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int imageUnit))
                {
                    UavAccessModel access = parts[3].Trim() switch
                    {
                        "Read" => UavAccessModel.Read,
                        "Write" => UavAccessModel.Write,
                        _ => UavAccessModel.ReadWrite
                    };

                    images.Add(new ImageBinding(imageUnit, resource, access));
                }

                continue;
            }

            if (parts.Length < 2 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int unit))
                continue;

            string texture = parts[1].Trim();
            string sampler = parts.Length >= 3 ? parts[2].Trim() : "";
            if (texture.Length == 0) continue;

            samplers.Add(new CombinedSamplerBinding(unit, texture, sampler));
        }

        return passClass is null
            ? null
            : new GLBindingMap(passClass, samplers.ToImmutable(), buffers.ToImmutable(), images.ToImmutable());
    }
}

/// <summary>One texture/sampler pair and the texture unit both are bound to.</summary>
public readonly struct CombinedSamplerBinding
{
    public int Unit { get; }

    public string Texture { get; }

    /// <summary>Static sampler resource id, or empty for a texture used without sampling.</summary>
    public string Sampler { get; }

    public CombinedSamplerBinding(int unit, string texture, string sampler)
    {
        Unit = unit;
        Texture = texture;
        Sampler = sampler;
    }
}

/// <summary>One storage buffer and the shader storage buffer binding point it uses.</summary>
public readonly struct StorageBufferBinding
{
    public int Unit { get; }

    public string Resource { get; }

    public StorageBufferBinding(int unit, string resource)
    {
        Unit = unit;
        Resource = resource;
    }
}

/// <summary>One unordered-access texture and the image unit it is bound to.</summary>
public readonly struct ImageBinding
{
    public int Unit { get; }

    public string Resource { get; }

    public UavAccessModel Access { get; }

    public ImageBinding(int unit, string resource, UavAccessModel access)
    {
        Unit = unit;
        Resource = resource;
        Access = access;
    }
}
