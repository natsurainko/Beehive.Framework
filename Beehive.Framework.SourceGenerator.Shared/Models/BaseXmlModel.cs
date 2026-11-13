namespace Beehive.Framework.SourceGenerator.Shared.Models;

public abstract class BaseXmlModel(XmlFile xmlFile, XElement element)
{
    public XmlFile XmlFile { get; } = xmlFile;

    public XElement XElement { get; } = element;
}
