using System.Globalization;
using System.Xml;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanNearQuery"/>.
/// </summary>
public class SpanNearBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;

    public SpanNearBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        string slopString = DOMUtils.GetAttributeOrFail(e, "slop");
        int slop = int.Parse(slopString, CultureInfo.InvariantCulture);
        bool inOrder = DOMUtils.GetAttribute(e, "inOrder", false);
        List<SpanQuery> spans = new List<SpanQuery>();
        for (XmlNode kid = e.FirstChild; kid != null; kid = kid.NextSibling)
        {
            if (kid.NodeType == XmlNodeType.Element)
            {
                spans.Add(factory.GetSpanQuery((XmlElement)kid));
            }
        }

        return new SpanNearQuery(spans.ToArray(), slop, inOrder);
    }
}
