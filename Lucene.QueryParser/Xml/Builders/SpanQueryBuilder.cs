using System.Xml;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

public interface ISpanQueryBuilder : IQueryBuilder
{
    SpanQuery GetSpanQuery(XmlElement e);
}
