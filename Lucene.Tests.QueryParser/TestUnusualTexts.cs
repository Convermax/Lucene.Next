using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using SurroundParser = Lucene.QueryParsers.Surround.Parser.QueryParser;

namespace Lucene.QueryParsers;

/// <summary>
/// Our own: texts on which our parsers once differed from Java's, though all of Java's tests passed. <c>index-check java</c> compares them on
/// thousands of random texts.
/// </summary>
public class TestUnusualTexts : LuceneTestCase
{
    public virtual void TestErrorBesideACharacterThatIsNotAscii()
    {
        using Analyzer analyzer = new MockAnalyzer(Random());
        Exception open = ExpectThrows(typeof(Classic.ParseException), () => new QueryParser("text", analyzer).Parse("\"日本"));
        AssertTrue(open.Message, open.Message.EndsWith("Encountered: <EOF> after prefix \"\\\"\\u65e5\\u672c\" (in lexical state 2)", StringComparison.Ordinal));
        Exception second = ExpectThrows(typeof(Surround.Parser.ParseException), () => SurroundParser.Parse("a é"));
        AssertTrue(second.Message, second.Message.Contains("\\u00e9", StringComparison.Ordinal));
    }

    public virtual void TestQuotedWordsOfTheSurroundParser()
    {
        AssertEquals("\"wo rd\"", SurroundParser.Parse("\"wo rd\"").ToString());
        AssertEquals("\"wo r\"*", SurroundParser.Parse("\"wo r\"*").ToString());
        AssertEquals("(a 3w \"b c\")", SurroundParser.Parse("a 3w \"b c\"").ToString());
    }

    /// <summary>
    /// Java takes "2," for no number, so the slop is what it is without one. .NET reads a comma between or after digits over.
    /// </summary>
    public virtual void TestSlopWithAComma()
    {
        using Analyzer analyzer = new MockAnalyzer(Random());
        AssertEquals("text:\"a b\"", new QueryParser("text", analyzer).Parse("\"a b\"~2,").ToString());
        AssertEquals("text:\"a b\"~2", new QueryParser("text", analyzer).Parse("\"a b\"~2").ToString());
    }

    public virtual void TestRangesThatAreNoDates()
    {
        using Analyzer analyzer = new MockAnalyzer(Random());
        AssertEquals("price:[10 TO 50]", new QueryParser("text", analyzer).Parse("price:[10 TO 50]").ToString());
        AssertEquals("price:[* TO 50}", new QueryParser("text", analyzer).Parse("price:[* TO 50}").ToString());
    }
}
