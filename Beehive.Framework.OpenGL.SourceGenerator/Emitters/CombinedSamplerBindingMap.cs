using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Beehive.Framework.OpenGL.SourceGenerator.Emitters;

/// <summary>
/// Texture unit and sampler assignments produced by the OpenGL shader build task.
/// spirv-cross combines every texture/sampler pair into a single GLSL sampler uniform,
/// so only the build step can determine which texture and sampler share a texture unit.
/// </summary>
public sealed class CombinedSamplerBindingMap
{
    public string PassClass { get; }

    public ImmutableArray<CombinedSamplerBinding> Bindings { get; }

    private CombinedSamplerBindingMap(string passClass, ImmutableArray<CombinedSamplerBinding> bindings)
    {
        PassClass = passClass;
        Bindings = bindings;
    }

    public static CombinedSamplerBindingMap? TryParse(AdditionalText file, CancellationToken cancellationToken)
    {
        var text = file.GetText(cancellationToken);
        if (text is null) return null;

        string? passClass = null;
        var bindings = ImmutableArray.CreateBuilder<CombinedSamplerBinding>();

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

            if (parts.Length < 2 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int unit))
                continue;

            string texture = parts[1].Trim();
            string sampler = parts.Length >= 3 ? parts[2].Trim() : "";
            if (texture.Length == 0) continue;

            bindings.Add(new CombinedSamplerBinding(unit, texture, sampler));
        }

        return passClass is null ? null : new CombinedSamplerBindingMap(passClass, bindings.ToImmutable());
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
