using System.Xml;
using Lucene.Queries.Spans;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Base class for span query builders that apply an optional top-level boost.
/// </summary>
public abstract class SpanBuilderBase : ISpanQueryBuilder
{
    public virtual Query GetQuery(XmlElement e)
    {
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        SpanQuery q = GetSpanQuery(e);
        if (boost == 1.0F)
        {
            return q;
        }

        return new BoostQuery(q, boost);
    }

    public abstract SpanQuery GetSpanQuery(XmlElement e);
}
