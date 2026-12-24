using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Surround.Query;

public class Test01Exceptions : LuceneTestCase
{
    internal bool verbose = false;
    /* to show actual parsing error messages */
    internal readonly string fieldName = "bi";
    internal string[] exceptionQueries = new[]
    {
        "*",
        "a*",
        "ab*",
        "?",
        "a?",
        "ab?",
        "a???b",
        "a?",
        "a*b?",
        "word1 word2",
        "word2 AND",
        "word1 OR",
        "AND(word2)",
        "AND(word2,)",
        "AND(word2,word1,)",
        "OR(word2)",
        "OR(word2 ,",
        "OR(word2 , word1 ,)",
        "xx NOT",
        "xx (a AND b)",
        "(a AND b",
        "a OR b)",
        "or(word2+ not ord+, and xyz,def)",
        ""
    };
    public virtual void DoTest01Exceptions()
    {
        string m = ExceptionQueryTestFacade.GetFailQueries(exceptionQueries, verbose);
        if (m.Length > 0)
        {
            Fail("No ParseException for:\n" + m);
        }
    }
}
