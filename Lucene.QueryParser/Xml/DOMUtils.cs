using System.Globalization;
using System.Text;
using System.Xml;

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Helper methods for parsing XML.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class DOMUtils
{
    private DOMUtils()
    {
    }

    public static XmlElement GetChildByTagOrFail(XmlElement e, string name)
    {
        XmlElement kid = GetChildByTagName(e, name);
        if (kid == null)
        {
            throw new ParserException(e.Name + " missing \"" + name + "\" child element");
        }

        return kid;
    }

    public static XmlElement GetFirstChildOrFail(XmlElement e)
    {
        XmlElement kid = GetFirstChildElement(e);
        if (kid == null)
        {
            throw new ParserException(e.Name + " does not contain a child element");
        }

        return kid;
    }

    public static string GetAttributeOrFail(XmlElement e, string name)
    {
        string v = e.GetAttribute(name);
        if (v == null)
        {
            throw new ParserException(e.Name + " missing \"" + name + "\" attribute");
        }

        return v;
    }

    public static string GetAttributeWithInheritanceOrFail(XmlElement e, string name)
    {
        string v = GetAttributeWithInheritance(e, name);
        if (v == null)
        {
            throw new ParserException(e.Name + " missing \"" + name + "\" attribute");
        }

        return v;
    }

    public static string GetNonBlankTextOrFail(XmlElement e)
    {
        string v = GetText(e);
        if (v != null)
        {
            v = v.Trim();
        }

        if (string.IsNullOrEmpty(v))
        {
            throw new ParserException(e.Name + " has no text");
        }

        return v;
    }

    public static XmlElement GetChildByTagName(XmlElement e, string name)
    {
        for (XmlNode kid = e.FirstChild; kid != null; kid = kid.NextSibling)
        {
            if (kid.NodeType == XmlNodeType.Element && name.Equals(kid.Name, StringComparison.Ordinal))
            {
                return (XmlElement)kid;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns an attribute value from this node, or first parent node with this attribute defined, or <c>null</c>.
    /// </summary>
    public static string GetAttributeWithInheritance(XmlElement element, string attributeName)
    {
        string result = element.GetAttribute(attributeName);
        if (string.IsNullOrEmpty(result))
        {
            XmlNode n = element.ParentNode;
            if (n == element || n == null)
            {
                return null;
            }

            if (n is XmlElement parent)
            {
                return GetAttributeWithInheritance(parent, attributeName);
            }

            return null;
        }

        return result;
    }

    public static string GetChildTextByTagName(XmlElement e, string tagName)
    {
        XmlElement child = GetChildByTagName(e, tagName);
        return child != null ? GetText(child) : null;
    }

    public static XmlElement InsertChild(XmlElement parent, string tagName, string text)
    {
        XmlElement child = parent.OwnerDocument.CreateElement(tagName);
        parent.AppendChild(child);
        if (text != null)
        {
            child.AppendChild(child.OwnerDocument.CreateTextNode(text));
        }

        return child;
    }

    public static string GetAttribute(XmlElement element, string attributeName, string deflt)
    {
        string result = element.GetAttribute(attributeName);
        return string.IsNullOrEmpty(result) ? deflt : result;
    }

    public static float GetAttribute(XmlElement element, string attributeName, float deflt)
    {
        string result = element.GetAttribute(attributeName);
        return string.IsNullOrEmpty(result) ? deflt : float.Parse(result, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public static int GetAttribute(XmlElement element, string attributeName, int deflt)
    {
        string result = element.GetAttribute(attributeName);
        return string.IsNullOrEmpty(result) ? deflt : int.Parse(result, CultureInfo.InvariantCulture);
    }

    public static bool GetAttribute(XmlElement element, string attributeName, bool deflt)
    {
        string result = element.GetAttribute(attributeName);
        return string.IsNullOrEmpty(result) ? deflt : string.Equals(result, "true", StringComparison.OrdinalIgnoreCase);
    }

    public static string GetText(XmlNode e)
    {
        StringBuilder sb = new StringBuilder();
        GetTextBuffer(e, sb);
        return sb.ToString();
    }

    public static XmlElement GetFirstChildElement(XmlElement element)
    {
        for (XmlNode kid = element.FirstChild; kid != null; kid = kid.NextSibling)
        {
            if (kid.NodeType == XmlNodeType.Element)
            {
                return (XmlElement)kid;
            }
        }

        return null;
    }

    private static void GetTextBuffer(XmlNode e, StringBuilder sb)
    {
        for (XmlNode kid = e.FirstChild; kid != null; kid = kid.NextSibling)
        {
            switch (kid.NodeType)
            {
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.SignificantWhitespace:
                    sb.Append(kid.Value);
                    break;
                case XmlNodeType.Element:
                case XmlNodeType.EntityReference:
                    GetTextBuffer(kid, sb);
                    break;
            }
        }
    }
}
