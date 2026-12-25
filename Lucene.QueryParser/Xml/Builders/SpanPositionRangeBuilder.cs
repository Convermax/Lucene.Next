using System.Xml;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanPositionRangeQuery"/>.
/// </summary>
public class SpanPositionRangeBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;

    public SpanPositionRangeBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        int start = DOMUtils.GetAttribute(e, "start", 1);
        int end = DOMUtils.GetAttribute(e, "end", 1);
        XmlElement child = DOMUtils.GetFirstChildElement(e);
        SpanQuery q = factory.GetSpanQuery(child);
        return new SpanPositionRangeQuery(q, start, end);
    }
}
