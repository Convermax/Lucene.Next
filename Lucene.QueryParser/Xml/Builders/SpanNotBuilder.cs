using System.Xml;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanNotQuery"/>.
/// </summary>
public class SpanNotBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;

    public SpanNotBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        XmlElement includeElem = DOMUtils.GetChildByTagOrFail(e, "Include");
        includeElem = DOMUtils.GetFirstChildOrFail(includeElem);
        XmlElement excludeElem = DOMUtils.GetChildByTagOrFail(e, "Exclude");
        excludeElem = DOMUtils.GetFirstChildOrFail(excludeElem);
        SpanQuery include = factory.GetSpanQuery(includeElem);
        SpanQuery exclude = factory.GetSpanQuery(excludeElem);
        return new SpanNotQuery(include, exclude);
    }
}
