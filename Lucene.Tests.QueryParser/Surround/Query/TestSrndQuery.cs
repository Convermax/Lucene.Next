using Lucene.QueryParsers.Surround.Parser;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Surround.Query;

public class TestSrndQuery : LuceneTestCase
{
    internal virtual void CheckEqualParsings(string s1, string s2)
    {
        string fieldName = "foo";
        BasicQueryFactory qf = new BasicQueryFactory(16);
        Search.Query lq1, lq2;
        lq1 = QueryParser.Parse(s1).MakeLuceneQueryField(fieldName, qf);
        lq2 = QueryParser.Parse(s2).MakeLuceneQueryField(fieldName, qf);
        QueryUtils.CheckEqual(lq1, lq2);
    }

    public virtual void TestHashEquals()
    {
        // grab some sample queries from Test02Boolean and Test03Distance and
        // check there hashes and equals
        CheckEqualParsings("word1 w word2", " word1  w  word2 ");
        CheckEqualParsings("2N(w1,w2,w3)", " 2N(w1, w2 , w3)");
        CheckEqualParsings("abc?", " abc? ");
        CheckEqualParsings("w*rd?", " w*rd?");
    }
}
