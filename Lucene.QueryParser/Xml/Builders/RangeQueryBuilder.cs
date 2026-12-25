using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="TermRangeQuery"/>.
/// </summary>
public class RangeQueryBuilder : IQueryBuilder
{
    public virtual Query GetQuery(XmlElement e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritance(e, "fieldName");
        string lowerTerm = e.GetAttribute("lowerTerm");
        string upperTerm = e.GetAttribute("upperTerm");
        bool includeLower = DOMUtils.GetAttribute(e, "includeLower", true);
        bool includeUpper = DOMUtils.GetAttribute(e, "includeUpper", true);
        return TermRangeQuery.NewStringRange(fieldName, lowerTerm, upperTerm, includeLower, includeUpper);
    }
}
