using Lucene.QueryParsers.Classic;

namespace Lucene.QueryParsers.Ext;

public record ExtensionQuery(QueryParser topLevelParser, string field, string rawQueryString)
{
}
