global using System;
global using System.Collections.Immutable;
global using System.Linq;
global using System.Xml;
global using System.Xml.Linq;
global using Microsoft.CodeAnalysis;
global using Microsoft.CodeAnalysis.CSharp.Syntax;
global using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;
global using static Beehive.Framework.SourceGenerator.Common.Helpers.SyntaxHelper;

global using XmlFile = (
    string Path,
    Microsoft.CodeAnalysis.Text.SourceText Text,
    System.Xml.Linq.XDocument? Document,
    System.Xml.XmlException? Exception);
