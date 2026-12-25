using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.QueryParsers.Xml.Builders;

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Assembles a QueryBuilder which uses Query objects from <c>Lucene.Queries</c> in addition to core queries.
/// </summary>
public class CorePlusQueriesParser : CoreParser
{
    public CorePlusQueriesParser(Analyzer analyzer, QueryParser parser) : this(null, analyzer, parser)
    {
    }

    public CorePlusQueriesParser(string defaultField, Analyzer analyzer) : this(defaultField, analyzer, null)
    {
    }

    protected CorePlusQueriesParser(string defaultField, Analyzer analyzer, QueryParser parser) : base(defaultField, analyzer, parser)
    {
        string[] fields = ["contents"];
        queryFactory.AddBuilder("LikeThisQuery", new LikeThisQueryBuilder(analyzer, fields));
    }
}
