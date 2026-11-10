global using System;
global using Microsoft.CodeAnalysis;

global using XmlFile = (
    string Path,
    Microsoft.CodeAnalysis.Text.SourceText Text,
    System.Xml.Linq.XDocument? Document,
    System.Xml.XmlException? Exception);
