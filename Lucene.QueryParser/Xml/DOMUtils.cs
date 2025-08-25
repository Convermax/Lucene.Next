using Javax.Xml.Parsers;
using Org.W3c.Dom;
using Org.Xml.Sax;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Xml;
public class DOMUtils
{
    public static Element GetChildByTagOrFail(Element e, string name)
    {
        Element kid = GetChildByTagName(e, name);
        if (null == kid)
        {
            throw new ParserException(e.GetTagName() + " missing \"" + name + "\" child element");
        }

        return kid;
    }

    public static Element GetFirstChildOrFail(Element e)
    {
        Element kid = GetFirstChildElement(e);
        if (null == kid)
        {
            throw new ParserException(e.GetTagName() + " does not contain a child element");
        }

        return kid;
    }

    public static string GetAttributeOrFail(Element e, string name)
    {
        string v = e.GetAttribute(name);
        if (null == v)
        {
            throw new ParserException(e.GetTagName() + " missing \"" + name + "\" attribute");
        }

        return v;
    }

    public static string GetAttributeWithInheritanceOrFail(Element e, string name)
    {
        string v = GetAttributeWithInheritance(e, name);
        if (null == v)
        {
            throw new ParserException(e.GetTagName() + " missing \"" + name + "\" attribute");
        }

        return v;
    }

    public static string GetNonBlankTextOrFail(Element e)
    {
        string v = GetText(e);
        if (null != v)
            v = v.Trim();
        if (null == v || 0 == v.Length())
        {
            throw new ParserException(e.GetTagName() + " has no text");
        }

        return v;
    }

    /* Convenience method where there is only one child Element of a given name */
    public static Element GetChildByTagName(Element e, string name)
    {
        for (Node kid = e.GetFirstChild(); kid != null; kid = kid.GetNextSibling())
        {
            if ((kid.GetNodeType() == Node.ELEMENT_NODE) && (name.Equals(kid.GetNodeName())))
            {
                return (Element)(kid);
            }
        }

        return null;
    }

    /// <summary>
    /// Returns an attribute value from this node, or first parent node with this attribute defined
    /// </summary>
    /// <returns>A non-zero-length value if defined, otherwise null</returns>
    public static string GetAttributeWithInheritance(Element element, string attributeName)
    {
        string result = element.GetAttribute(attributeName);
        if ((result == null) || (result.IsEmpty()))
        {
            Node n = element.GetParentNode();
            if ((n == element) || (n == null))
            {
                return null;
            }

            if (n is Element)
            {
                Element parent = (Element)(n);
                return GetAttributeWithInheritance(parent, attributeName);
            }

            // we reached the top level of the document without finding attribute
            return null;
        }

        return result;
    }

    /* Convenience method where there is only one child Element of a given name */
    public static string GetChildTextByTagName(Element e, string tagName)
    {
        Element child = GetChildByTagName(e, tagName);
        return child != null ? GetText(child) : null;
    }

    /* Convenience method to append a new child with text*/
    public static Element InsertChild(Element parent, string tagName, string text)
    {
        Element child = parent.GetOwnerDocument().CreateElement(tagName);
        parent.AppendChild(child);
        if (text != null)
        {
            child.AppendChild(child.GetOwnerDocument().CreateTextNode(text));
        }

        return child;
    }

    public static string GetAttribute(Element element, string attributeName, string deflt)
    {
        string result = element.GetAttribute(attributeName);
        return (result == null) || (result.IsEmpty()) ? deflt : result;
    }

    public static float GetAttribute(Element element, string attributeName, float deflt)
    {
        string result = element.GetAttribute(attributeName);
        return (result == null) || (result.IsEmpty()) ? deflt : Float.ParseFloat(result);
    }

    public static int GetAttribute(Element element, string attributeName, int deflt)
    {
        string result = element.GetAttribute(attributeName);
        return (result == null) || (result.IsEmpty()) ? deflt : int.Parse(result);
    }

    public static bool GetAttribute(Element element, string attributeName, bool deflt)
    {
        string result = element.GetAttribute(attributeName);
        return (result == null) || (result.IsEmpty()) ? deflt : Boolean.ValueOf(result);
    }

    public static string GetText(Node e)
    {
        StringBuilder sb = new StringBuilder();
        GetTextBuffer(e, sb);
        return sb.ToString();
    }

    public static Element GetFirstChildElement(Element element)
    {
        for (Node kid = element.GetFirstChild(); kid != null; kid = kid.GetNextSibling())
        {
            if (kid.GetNodeType() == Node.ELEMENT_NODE)
            {
                return (Element)(kid);
            }
        }

        return null;
    }

    private static void GetTextBuffer(Node e, StringBuilder sb)
    {
        for (Node kid = e.GetFirstChild(); kid != null; kid = kid.GetNextSibling())
        {
            switch (kid.GetNodeType())
            {
                case Node.TEXT_NODE:
                {
                    sb.Append(kid.GetNodeValue());
                    break;
                }

                case Node.ELEMENT_NODE:
                {
                    GetTextBuffer(kid, sb);
                    break;
                }

                case Node.ENTITY_REFERENCE_NODE:
                {
                    GetTextBuffer(kid, sb);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Helper method to parse an XML file into a DOM tree, given a reader.
    /// </summary>
    /// <param name = "is">reader of the XML file to be parsed</param>
    /// <returns>an org.w3c.dom.Document object</returns>
    public static Lucene.Document.Document LoadXML(System.IO.TextReader @is)
    {
        DocumentBuilderFactory dbf = DocumentBuilderFactory.NewInstance();
        DocumentBuilder db = null;
        try
        {
            db = dbf.NewDocumentBuilder();
        }
        catch (Exception se)
        {
            throw new Exception("Parser configuration error", se);
        }

        // Step 3: parse the input file
        org.w3c.dom.Document doc = null;
        try
        {
            doc = db.Parse(new InputSource(@is)); // doc = db.parse(is);
        }
        catch (Exception se)
        {
            throw new Exception("Error parsing file:" + se, se);
        }

        return doc;
    }
}