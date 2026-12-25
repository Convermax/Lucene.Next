using System.Xml;
using Lucene.Index;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanTermQuery"/>.
/// </summary>
public class SpanTermBuilder : SpanBuilderBase
{
    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        return new SpanTermQuery(new Term(fieldName, value));
    }
}
