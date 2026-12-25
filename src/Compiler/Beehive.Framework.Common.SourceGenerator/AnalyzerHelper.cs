using Microsoft.CodeAnalysis.Diagnostics;

namespace Beehive.Framework.Common.SourceGenerator;

internal static class AnalyzerHelper
{
    // ---------------------------------------------------------------
    // File path helpers
    // ---------------------------------------------------------------

    public static string? GetProjectDirectory(AdditionalFileAnalysisContext context)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        if (options.TryGetValue("build_property.ProjectDir", out var projectDir)
            && !string.IsNullOrEmpty(projectDir))
        {
            return projectDir;
        }

        return GetFileDirectory(context);
    }

    // Pass definitions are resolved relative to the pipeline file itself,
    // matching the source generator behavior.
    public static string? GetFileDirectory(AdditionalFileAnalysisContext context)
    {
        var filePath = context.AdditionalFile.Path;
        return string.IsNullOrEmpty(filePath) ? null : Path.GetDirectoryName(filePath);
    }

    public static string? ResolvePath(string path, string? baseDir)
    {
        if (string.IsNullOrEmpty(path)) return null;

        try
        {
            if (Path.IsPathRooted(path)) return path;
            if (baseDir is null) return null;
            return Path.GetFullPath(Path.Combine(baseDir, path));
        }
        catch
        {
            return null;
        }
    }

    // ---------------------------------------------------------------
    // Texture format capability matrix
    // ---------------------------------------------------------------

    public static bool SupportsClearColor(string format) => format switch
    {
        "R8G8B8A8_UNorm"      or
        "R16G16B16A16_Float"  or
        "R32G32B32A32_Float"  or
        "R8_UNorm"            or
        "R16_Float"           or
        "R32_Float"           => true,
        _                     => false
    };

    public static bool SupportsClearDepth(string format) => format switch
    {
        "D32_Float"           or
        "D24_UNorm_S8_UInt"   => true,
        _                     => false
    };

    public static bool SupportsClearStencil(string format) => format switch
    {
        "D24_UNorm_S8_UInt"   => true,
        _                     => false
    };
}
