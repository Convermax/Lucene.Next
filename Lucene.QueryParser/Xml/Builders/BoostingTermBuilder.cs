using System.Xml;
using Lucene.Index;
using Lucene.Queries.Payloads;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="PayloadScoreQuery"/>.
/// </summary>
public class BoostingTermBuilder : SpanBuilderBase
{
    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        return new PayloadScoreQuery(new SpanTermQuery(new Term(fieldName, value)), new AveragePayloadFunction(), bytes => bytes == null ? 1 : bytes.Bytes[bytes.Offset]);
    }
}
