using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="MatchAllDocsQuery"/>.
/// </summary>
public class MatchAllDocsQueryBuilder : IQueryBuilder
{
    public virtual Query GetQuery(XmlElement e)
    {
        return MatchAllDocsQuery.Instance;
    }
}
