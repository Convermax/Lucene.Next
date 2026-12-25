using System.Xml;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="TermQuery"/>.
/// </summary>
public class TermQueryBuilder : IQueryBuilder
{
    public virtual Query GetQuery(XmlElement e)
    {
        string field = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        Query tq = new TermQuery(new Term(field, value));
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            tq = new BoostQuery(tq, boost);
        }

        return tq;
    }
}
