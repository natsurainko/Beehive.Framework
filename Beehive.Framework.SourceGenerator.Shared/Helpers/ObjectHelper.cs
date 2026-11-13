namespace Beehive.Framework.SourceGenerator.Shared.Helpers;

public static class ObjectHelper
{
    public static T WhenNull<T>(this T obj, Action action)
    {
        if (obj == null) action();
        return obj;
    }
}
