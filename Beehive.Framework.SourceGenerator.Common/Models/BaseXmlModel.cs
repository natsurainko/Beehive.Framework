namespace Beehive.Framework.SourceGenerator.Common.Models;

public abstract class BaseXmlModel(XmlFile xmlFile, XElement element)
{
    public XmlFile XmlFile { get; } = xmlFile;

    public XElement XElement { get; } = element;
}
