using System.Reflection;

namespace Beehive.Framework.Content;

public static class ShaderResources
{
    public static byte[] ReadFromAssembly(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Shader resource not found: {resourceName}");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
