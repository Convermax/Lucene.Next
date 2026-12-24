using Lucene.Queryparser.Classic;

namespace Lucene.Queryparser.Ext;

public record ExtensionQuery(QueryParser topLevelParser, string field, string rawQueryString)
{
}
