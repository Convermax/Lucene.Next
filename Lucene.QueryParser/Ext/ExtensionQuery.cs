using Lucene.QueryParsers.Classic;

namespace Lucene.QueryParsers.Ext;

/// <summary>
/// <see cref="ExtensionQuery"/> holds all query components extracted from the original query string like
/// the query field and the extension query string.
/// </summary>
/// <param name="topLevelParser">the top level parser</param>
/// <param name="field">the query field</param>
/// <param name="rawQueryString">the raw extension query string</param>
/// <seealso cref="Extensions"/>
/// <seealso cref="ExtendableQueryParser"/>
/// <seealso cref="ParserExtension"/>
public record ExtensionQuery(QueryParser topLevelParser, string field, string rawQueryString)
{
}
