using System.Collections;
using System.Collections.Generic;

namespace Beehive.Framework.SourceGenerator.Common.Helpers;

public readonly struct XmlIfWrapper<T>(T value)
{
    public bool HasValue { get; } = true;

    public XmlIfWrapper<TResult> Cast<TResult>(Func<T, TResult> converter)
    {
        return HasValue
            ? new XmlIfWrapper<TResult>(converter(value))
            : default;
    }

    public XmlIfWrapper<IEnumerable<TResult>> OfType<TResult>()
    {
        if (!HasValue)
            return default;

        if (value is not IEnumerable source)
            throw new InvalidOperationException("The wrapped value must be enumerable.");

        return new XmlIfWrapper<IEnumerable<TResult>>(source.OfType<TResult>());
    }
    
    public XmlIfWrapper<T> ResultTo(Action<T> action)
    {
        if (HasValue)
            action(value);

        return this;
    }
}

public static class XmlLinqHelper
{
    public static XName Key(this XNamespace ns, string key) => ns + key;
    
    public static bool ExistsElement(this XElement element, XName elementName) => element.Element(elementName) != null;
    
    public static string MustAttribute(this XElement element, XName attributeName) 
        => element.Attribute(attributeName)!.Value.Trim();
    
    public static T MustAttribute<T>(this XElement element, XName attributeName, Func<string, T> converter) 
        => converter(element.MustAttribute(attributeName));
    
    public static XElement MustElement(this XElement element, XName elementName)
        => element.Element(elementName)!;

    public static XmlIfWrapper<XElement> IfElement(this XElement element, XName elementName)
    {
        var target = element.Element(elementName);
        return target != null
            ? new XmlIfWrapper<XElement>(target)
            : default;
    }
    
    public static XmlIfWrapper<XAttribute> IfAttribute(this XElement element, XName attributeName)
    {
        var target = element.Attribute(attributeName);
        return target != null
            ? new XmlIfWrapper<XAttribute>(target)
            : default;
    }
    
    public static XmlIfWrapper<XAttribute> IfAttribute(this XElement element, XName attributeName, Action elseAction)
    {
        var target = element.Attribute(attributeName);
        if (target != null) return new XmlIfWrapper<XAttribute>(target);

        elseAction();
        return default;
    }
}

public static class XmlIfWrapperLinqExtensions
{
    public static XmlIfWrapper<IEnumerable<XElement>> Elements(this XmlIfWrapper<XElement> source)
        => source.Cast(item => item.Elements());
    
    public static XmlIfWrapper<IEnumerable<T>> Where<T>(this XmlIfWrapper<IEnumerable<T>> source, Func<T, bool> predicate)
        => source.Cast(items => items.Where(predicate));

    public static XmlIfWrapper<IEnumerable<TResult>> Select<T, TResult>(this XmlIfWrapper<IEnumerable<T>> source, Func<T, TResult> selector) 
        => source.Cast(items => items.Select(selector));

    public static XmlIfWrapper<IEnumerable<TResult>> SelectMany<T, TResult>(this XmlIfWrapper<IEnumerable<T>> source, Func<T, IEnumerable<TResult>> selector) 
        => source.Cast(items => items.SelectMany(selector));

    public static XmlIfWrapper<T[]> ToArray<T>(this XmlIfWrapper<IEnumerable<T>> source) 
        => source.Cast(items => items.ToArray());

    public static XmlIfWrapper<List<T>> ToList<T>(this XmlIfWrapper<IEnumerable<T>> source) 
        => source.Cast(items => items.ToList());
}
