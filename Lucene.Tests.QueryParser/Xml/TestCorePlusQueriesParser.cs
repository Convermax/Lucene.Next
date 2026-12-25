using Lucene.Analysis;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml;

public class TestCorePlusQueriesParser : TestCoreParser
{
    protected override CoreParser NewCoreParser(string defaultField, Analyzer analyzer)
    {
        return new CorePlusQueriesParser(defaultField, analyzer);
    }

    public virtual void TestLikeThisQueryXML()
    {
        Query q = Parse("LikeThisQuery.xml");
        DumpResults("like this", q, 5);
    }
}
