using System.Xml;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanFirstQuery"/>.
/// </summary>
public class SpanFirstBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;

    public SpanFirstBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        int end = DOMUtils.GetAttribute(e, "end", 1);
        XmlElement child = DOMUtils.GetFirstChildElement(e);
        SpanQuery q = factory.GetSpanQuery(child);
        return new SpanFirstQuery(q, end);
    }
}
