using System.Xml;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanOrQuery"/>.
/// </summary>
public class SpanOrBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;

    public SpanOrBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        List<SpanQuery> clausesList = new List<SpanQuery>();
        for (XmlNode kid = e.FirstChild; kid != null; kid = kid.NextSibling)
        {
            if (kid.NodeType == XmlNodeType.Element)
            {
                clausesList.Add(factory.GetSpanQuery((XmlElement)kid));
            }
        }

        return new SpanOrQuery(clausesList.ToArray());
    }
}
