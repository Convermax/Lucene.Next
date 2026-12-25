using System.Text;
using Lucene.Analysis;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
using static Lucene.QueryParsers.Simple.SimpleQueryParser;

namespace Lucene.QueryParsers.Simple;

public class TestSimpleQueryParser : LuceneTestCase
{
    /// <summary>
    /// helper to parse a query with whitespace+lowercase analyzer across "field", with default
    /// operator of MUST
    /// </summary>
    private Query Parse(string text)
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, "field");
        parser.SetDefaultOperator(Occur.Must);
        return parser.Parse(text);
    }

    /// <summary>
    /// helper to parse a query with whitespace+lowercase analyzer across "field", with default
    /// operator of MUST
    /// </summary>
    private Query Parse(string text, int flags)
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, Collections.SingletonMap("field", 1F), flags);
        parser.SetDefaultOperator(Occur.Must);
        return parser.Parse(text);
    }

    /// <summary>
    /// test a simple term
    /// </summary>
    public virtual void TestTerm()
    {
        Query expected = new TermQuery(new Term("field", "foobar"));
        AssertEquals(expected, Parse("foobar"));
    }

    /// <summary>
    /// test a fuzzy query
    /// </summary>
    public virtual void TestFuzzy()
    {
        Query regular = new TermQuery(new Term("field", "foobar"));
        Query expected = new FuzzyQuery(new Term("field", "foobar"), 2);
        AssertEquals(expected, Parse("foobar~2"));
        AssertEquals(expected, Parse("foobar~"));
        AssertEquals(regular, Parse("foobar~a"));
        AssertEquals(regular, Parse("foobar~1a"));
        BooleanQuery.Builder @bool = new BooleanQuery.Builder();
        FuzzyQuery fuzzy = new FuzzyQuery(new Term("field", "foo"), LevenshteinAutomata.MaximumSupportedDistance);
        @bool.Add(fuzzy, Occur.Must);
        @bool.Add(new TermQuery(new Term("field", "bar")), Occur.Must);
        AssertEquals(@bool.Build(), Parse("foo~" + (LevenshteinAutomata.MaximumSupportedDistance + 1) + " bar"));
    }

    /// <summary>
    /// test a simple phrase
    /// </summary>
    public virtual void TestPhrase()
    {
        PhraseQuery expected = new PhraseQuery("field", "foo", "bar");
        AssertEquals(expected, Parse("\"foo bar\""));
    }

    /// <summary>
    /// test a simple phrase with various slop settings
    /// </summary>
    public virtual void TestPhraseWithSlop()
    {
        PhraseQuery expectedWithSlop = new PhraseQuery(2, "field", "foo", "bar");
        AssertEquals(expectedWithSlop, Parse("\"foo bar\"~2"));
        PhraseQuery expectedWithMultiDigitSlop = new PhraseQuery(10, "field", "foo", "bar");
        AssertEquals(expectedWithMultiDigitSlop, Parse("\"foo bar\"~10"));
        PhraseQuery expectedNoSlop = new PhraseQuery("field", "foo", "bar");
        AssertEquals("Ignore trailing tilde with no slop", expectedNoSlop, Parse("\"foo bar\"~"));
        AssertEquals("Ignore non-numeric trailing slop", expectedNoSlop, Parse("\"foo bar\"~a"));
        AssertEquals("Ignore non-numeric trailing slop", expectedNoSlop, Parse("\"foo bar\"~1a"));
        AssertEquals("Ignore negative trailing slop", expectedNoSlop, Parse("\"foo bar\"~-1"));
        PhraseQuery pq = new PhraseQuery(12, "field", "foo", "bar");
        BooleanQuery.Builder expectedBoolean = new BooleanQuery.Builder();
        expectedBoolean.Add(pq, Occur.Must);
        expectedBoolean.Add(new TermQuery(new Term("field", "baz")), Occur.Must);
        AssertEquals(expectedBoolean.Build(), Parse("\"foo bar\"~12 baz"));
    }

    /// <summary>
    /// test a simple prefix
    /// </summary>
    public virtual void TestPrefix()
    {
        PrefixQuery expected = new PrefixQuery(new Term("field", "foobar"));
        AssertEquals(expected, Parse("foobar*"));
    }

    /// <summary>
    /// test some AND'd terms using '+' operator
    /// </summary>
    public virtual void TestAND()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.Must);
        AssertEquals(expected.Build(), Parse("foo+bar"));
    }

    /// <summary>
    /// test some AND'd phrases using '+' operator
    /// </summary>
    public virtual void TestANDPhrase()
    {
        PhraseQuery phrase1 = new PhraseQuery("field", "foo", "bar");
        PhraseQuery phrase2 = new PhraseQuery("field", "star", "wars");
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(phrase1, Occur.Must);
        expected.Add(phrase2, Occur.Must);
        AssertEquals(expected.Build(), Parse("\"foo bar\"+\"star wars\""));
    }

    /// <summary>
    /// test some AND'd terms (just using whitespace)
    /// </summary>
    public virtual void TestANDImplicit()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.Must);
        AssertEquals(expected.Build(), Parse("foo bar"));
    }

    /// <summary>
    /// test some OR'd terms
    /// </summary>
    public virtual void TestOR()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.Should);
        AssertEquals(expected.Build(), Parse("foo|bar"));
        AssertEquals(expected.Build(), Parse("foo||bar"));
    }

    /// <summary>
    /// test some OR'd terms (just using whitespace)
    /// </summary>
    public virtual void TestORImplicit()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.Should);
        SimpleQueryParser parser = new SimpleQueryParser(new MockAnalyzer(Random()), "field");
        AssertEquals(expected.Build(), parser.Parse("foo bar"));
    }

    /// <summary>
    /// test some OR'd phrases using '|' operator
    /// </summary>
    public virtual void TestORPhrase()
    {
        PhraseQuery phrase1 = new PhraseQuery("field", "foo", "bar");
        PhraseQuery phrase2 = new PhraseQuery("field", "star", "wars");
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(phrase1, Occur.Should);
        expected.Add(phrase2, Occur.Should);
        AssertEquals(expected.Build(), Parse("\"foo bar\"|\"star wars\""));
    }

    /// <summary>
    /// test negated term
    /// </summary>
    public virtual void TestNOT()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.MustNot);
        expected.Add(MatchAllDocsQuery.Instance, Occur.Should);
        AssertEquals(expected.Build(), Parse("-foo"));
        AssertEquals(expected.Build(), Parse("-(foo)"));
        AssertEquals(expected.Build(), Parse("---foo"));
    }

    /// <summary>
    /// test crazy prefixes with multiple asterisks
    /// </summary>
    public virtual void TestCrazyPrefixes1()
    {
        Query expected = new PrefixQuery(new Term("field", "st*ar"));
        AssertEquals(expected, Parse("st*ar*"));
    }

    /// <summary>
    /// test prefixes with some escaping
    /// </summary>
    public virtual void TestCrazyPrefixes2()
    {
        Query expected = new PrefixQuery(new Term("field", "st*ar\\*"));
        AssertEquals(expected, Parse("st*ar\\\\**"));
    }

    /// <summary>
    /// not a prefix query! the prefix operator is escaped
    /// </summary>
    public virtual void TestTermInDisguise()
    {
        Query expected = new TermQuery(new Term("field", "st*ar\\*"));
        AssertEquals(expected, Parse("sT*Ar\\\\\\*"));
    }

    public virtual void TestGarbageTerm()
    {
        Query expected = new TermQuery(new Term("field", "star"));
        AssertEquals(expected, Parse("star"));
        AssertEquals(expected, Parse("star\n"));
        AssertEquals(expected, Parse("star\r"));
        AssertEquals(expected, Parse("star\t"));
        AssertEquals(expected, Parse("star("));
        AssertEquals(expected, Parse("star)"));
        AssertEquals(expected, Parse("star\""));
        AssertEquals(expected, Parse("\t \r\n\nstar   \n \r \t "));
        AssertEquals(expected, Parse("- + \"\" - star \\"));
    }

    public virtual void TestGarbageEmpty()
    {
        MatchNoDocsQuery expected = MatchNoDocsQuery.Instance;
        AssertEquals(expected, Parse(""));
        AssertEquals(expected, Parse("  "));
        AssertEquals(expected, Parse("  "));
        AssertEquals(expected, Parse("\\ "));
        AssertEquals(expected, Parse("\\ \\ "));
        AssertEquals(expected, Parse("\"\""));
        AssertEquals(expected, Parse("\" \""));
        AssertEquals(expected, Parse("\" \"|\" \""));
        AssertEquals(expected, Parse("(\" \"|\" \")"));
        AssertEquals(expected, Parse("\" \" \" \""));
        AssertEquals(expected, Parse("(\" \" \" \")"));
    }

    public virtual void TestGarbageAND()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        AssertEquals(expected.Build(), Parse("star wars"));
        AssertEquals(expected.Build(), Parse("star+wars"));
        AssertEquals(expected.Build(), Parse("     star     wars   "));
        AssertEquals(expected.Build(), Parse("     star +    wars   "));
        AssertEquals(expected.Build(), Parse("  |     star + + |   wars   "));
        AssertEquals(expected.Build(), Parse("  |     star + + |   wars   \\"));
    }

    public virtual void TestGarbageOR()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.Should);
        AssertEquals(expected.Build(), Parse("star|wars"));
        AssertEquals(expected.Build(), Parse("     star |    wars   "));
        AssertEquals(expected.Build(), Parse("  |     star | + |   wars   "));
        AssertEquals(expected.Build(), Parse("  +     star | + +   wars   \\"));
    }

    public virtual void TestGarbageNOT()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.MustNot);
        expected.Add(MatchAllDocsQuery.Instance, Occur.Should);
        AssertEquals(expected.Build(), Parse("-star"));
        AssertEquals(expected.Build(), Parse("---star"));
        AssertEquals(expected.Build(), Parse("- -star -"));
    }

    public virtual void TestGarbagePhrase()
    {
        PhraseQuery expected = new PhraseQuery("field", "star", "wars");
        AssertEquals(expected, Parse("\"star wars\""));
        AssertEquals(expected, Parse("\"star wars\\ \""));
        AssertEquals(expected, Parse("\"\" | \"star wars\""));
        AssertEquals(expected, Parse("          \"star wars\"        \"\"\\"));
    }

    public virtual void TestGarbageSubquery()
    {
        Query expected = new TermQuery(new Term("field", "star"));
        AssertEquals(expected, Parse("(star)"));
        AssertEquals(expected, Parse("(star))"));
        AssertEquals(expected, Parse("((star)"));
        AssertEquals(expected, Parse("     -()(star)        \n\n\r     "));
        AssertEquals(expected, Parse("| + - ( + - |      star    \n      ) \n"));
    }

    public virtual void TestCompoundAnd()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.Must);
        AssertEquals(expected.Build(), Parse("star wars empire"));
        AssertEquals(expected.Build(), Parse("star+wars + empire"));
        AssertEquals(expected.Build(), Parse(" | --star wars empire \n\\"));
    }

    public virtual void TestCompoundOr()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        AssertEquals(expected.Build(), Parse("star|wars|empire"));
        AssertEquals(expected.Build(), Parse("star|wars | empire"));
        AssertEquals(expected.Build(), Parse(" | --star|wars|empire \n\\"));
    }

    public virtual void TestComplex00()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.Should);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.Should);
        expected.Add(inner.Build(), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.Must);
        AssertEquals(expected.Build(), Parse("star|wars empire"));
        AssertEquals(expected.Build(), Parse("star|wars + empire"));
        AssertEquals(expected.Build(), Parse("star| + wars + ----empire |"));
    }

    public virtual void TestComplex01()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        expected.Add(inner.Build(), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        AssertEquals(expected.Build(), Parse("star wars | empire"));
        AssertEquals(expected.Build(), Parse("star + wars|empire"));
        AssertEquals(expected.Build(), Parse("star + | wars | ----empire +"));
    }

    public virtual void TestComplex02()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        expected.Add(inner.Build(), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "strikes")), Occur.Should);
        AssertEquals(expected.Build(), Parse("star wars | empire | strikes"));
        AssertEquals(expected.Build(), Parse("star + wars|empire | strikes"));
        AssertEquals(expected.Build(), Parse("star + | wars | ----empire | + --strikes \\"));
    }

    public virtual void TestComplex03()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        BooleanQuery.Builder inner2 = new BooleanQuery.Builder();
        inner2.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        inner2.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        inner.Add(inner2.Build(), Occur.Should);
        inner.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        inner.Add(new TermQuery(new Term("field", "strikes")), Occur.Should);
        expected.Add(inner.Build(), Occur.Must);
        expected.Add(new TermQuery(new Term("field", "back")), Occur.Must);
        AssertEquals(expected.Build(), Parse("star wars | empire | strikes back"));
        AssertEquals(expected.Build(), Parse("star + wars|empire | strikes + back"));
        AssertEquals(expected.Build(), Parse("star + | wars | ----empire | + --strikes + | --back \\"));
    }

    public virtual void TestComplex04()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        BooleanQuery.Builder inner2 = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        inner2.Add(new TermQuery(new Term("field", "strikes")), Occur.Must);
        inner2.Add(new TermQuery(new Term("field", "back")), Occur.Must);
        expected.Add(inner.Build(), Occur.Should);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        expected.Add(inner2.Build(), Occur.Should);
        AssertEquals(expected.Build(), Parse("(star wars) | empire | (strikes back)"));
        AssertEquals(expected.Build(), Parse("(star + wars) |empire | (strikes + back)"));
        AssertEquals(expected.Build(), Parse("(star + | wars |) | ----empire | + --(strikes + | --back) \\"));
    }

    public virtual void TestComplex05()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner1 = new BooleanQuery.Builder();
        BooleanQuery.Builder inner2 = new BooleanQuery.Builder();
        BooleanQuery.Builder inner3 = new BooleanQuery.Builder();
        BooleanQuery.Builder inner4 = new BooleanQuery.Builder();
        inner1.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        inner1.Add(new TermQuery(new Term("field", "wars")), Occur.Must);
        inner2.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        inner3.Add(new TermQuery(new Term("field", "strikes")), Occur.Must);
        inner3.Add(new TermQuery(new Term("field", "back")), Occur.Must);
        inner4.Add(new TermQuery(new Term("field", "jarjar")), Occur.MustNot);
        inner4.Add(MatchAllDocsQuery.Instance, Occur.Should);
        inner3.Add(inner4.Build(), Occur.Must);
        inner2.Add(inner3.Build(), Occur.Should);
        expected.Add(inner1.Build(), Occur.Should);
        expected.Add(inner2.Build(), Occur.Should);
        AssertEquals(expected.Build(), Parse("(star wars) | (empire | (strikes back -jarjar))"));
        AssertEquals(expected.Build(), Parse("(star + wars) |(empire | (strikes + back -jarjar) () )"));
        AssertEquals(expected.Build(), Parse("(star + | wars |) | --(--empire | + --(strikes + | --back + -jarjar) \"\" ) \""));
    }

    public virtual void TestComplex06()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner1 = new BooleanQuery.Builder();
        BooleanQuery.Builder inner2 = new BooleanQuery.Builder();
        BooleanQuery.Builder inner3 = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.Must);
        inner1.Add(new TermQuery(new Term("field", "wars")), Occur.Should);
        inner3.Add(new TermQuery(new Term("field", "empire")), Occur.Should);
        inner3.Add(new TermQuery(new Term("field", "strikes")), Occur.Should);
        inner2.Add(inner3.Build(), Occur.Must);
        inner2.Add(new TermQuery(new Term("field", "back")), Occur.Must);
        inner2.Add(new TermQuery(new Term("field", "jar+|jar")), Occur.Must);
        inner1.Add(inner2.Build(), Occur.Should);
        expected.Add(inner1.Build(), Occur.Must);
        AssertEquals(expected.Build(), Parse("star (wars | (empire | strikes back jar\\+\\|jar))"));
        AssertEquals(expected.Build(), Parse("star + (wars |(empire | strikes + back jar\\+\\|jar) () )"));
        AssertEquals(expected.Build(), Parse("star + (| wars | | --(--empire | + --strikes + | --back + jar\\+\\|jar) \"\" ) \""));
    }

    /// <summary>
    /// test a term with field weights
    /// </summary>
    public virtual void TestWeightedTerm()
    {
        Dictionary<string, float> weights = new LinkedHashMap<string, float>();
        weights.Put("field0", 5F);
        weights.Put("field1", 10F);
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        Query field0 = new TermQuery(new Term("field0", "foo"));
        field0 = new BoostQuery(field0, 5F);
        expected.Add(field0, Occur.Should);
        Query field1 = new TermQuery(new Term("field1", "foo"));
        field1 = new BoostQuery(field1, 10F);
        expected.Add(field1, Occur.Should);
        Analyzer analyzer = new MockAnalyzer(Random());
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, weights);
        AssertEquals(expected.Build(), parser.Parse("foo"));
    }

    /// <summary>
    /// test a more complex query with field weights
    /// </summary>
    public virtual void TestWeightedOR()
    {
        Dictionary<string, float> weights = new LinkedHashMap<string, float>();
        weights.Put("field0", 5F);
        weights.Put("field1", 10F);
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder foo = new BooleanQuery.Builder();
        Query field0 = new TermQuery(new Term("field0", "foo"));
        field0 = new BoostQuery(field0, 5F);
        foo.Add(field0, Occur.Should);
        Query field1 = new TermQuery(new Term("field1", "foo"));
        field1 = new BoostQuery(field1, 10F);
        foo.Add(field1, Occur.Should);
        expected.Add(foo.Build(), Occur.Should);
        BooleanQuery.Builder bar = new BooleanQuery.Builder();
        field0 = new TermQuery(new Term("field0", "bar"));
        field0 = new BoostQuery(field0, 5F);
        bar.Add(field0, Occur.Should);
        field1 = new TermQuery(new Term("field1", "bar"));
        field1 = new BoostQuery(field1, 10F);
        bar.Add(field1, Occur.Should);
        expected.Add(bar.Build(), Occur.Should);
        Analyzer analyzer = new MockAnalyzer(Random());
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, weights);
        AssertEquals(expected.Build(), parser.Parse("foo|bar"));
    }

    /// <summary>
    /// helper to parse a query with keyword analyzer across "field"
    /// </summary>
    private Query ParseKeyword(string text, int flags)
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, Collections.SingletonMap("field", 1F), flags);
        return parser.Parse(text);
    }

    /// <summary>
    /// test the ability to enable/disable phrase operator
    /// </summary>
    public virtual void TestDisablePhrase()
    {
        Query expected = new TermQuery(new Term("field", "\"test\""));
        AssertEquals(expected, ParseKeyword("\"test\"", ~PhraseOperator));
    }

    /// <summary>
    /// test the ability to enable/disable prefix operator
    /// </summary>
    public virtual void TestDisablePrefix()
    {
        Query expected = new TermQuery(new Term("field", "test*"));
        AssertEquals(expected, ParseKeyword("test*", ~PrefixOperator));
    }

    /// <summary>
    /// test the ability to enable/disable AND operator
    /// </summary>
    public virtual void TestDisableAND()
    {
        Query expected = new TermQuery(new Term("field", "foo+bar"));
        AssertEquals(expected, ParseKeyword("foo+bar", ~AndOperator));
        expected = new TermQuery(new Term("field", "+foo+bar"));
        AssertEquals(expected, ParseKeyword("+foo+bar", ~AndOperator));
    }

    /// <summary>
    /// test the ability to enable/disable OR operator
    /// </summary>
    public virtual void TestDisableOR()
    {
        Query expected = new TermQuery(new Term("field", "foo|bar"));
        AssertEquals(expected, ParseKeyword("foo|bar", ~OrOperator));
        expected = new TermQuery(new Term("field", "|foo|bar"));
        AssertEquals(expected, ParseKeyword("|foo|bar", ~OrOperator));
    }

    /// <summary>
    /// test the ability to enable/disable NOT operator
    /// </summary>
    public virtual void TestDisableNOT()
    {
        Query expected = new TermQuery(new Term("field", "-foo"));
        AssertEquals(expected, ParseKeyword("-foo", ~NotOperator));
    }

    /// <summary>
    /// test the ability to enable/disable precedence operators
    /// </summary>
    public virtual void TestDisablePrecedence()
    {
        Query expected = new TermQuery(new Term("field", "(foo)"));
        AssertEquals(expected, ParseKeyword("(foo)", ~PrecedenceOperators));
        expected = new TermQuery(new Term("field", ")foo("));
        AssertEquals(expected, ParseKeyword(")foo(", ~PrecedenceOperators));
    }

    /// <summary>
    /// test the ability to enable/disable escape operators
    /// </summary>
    public virtual void TestDisableEscape()
    {
        Query expected = new TermQuery(new Term("field", "foo\\bar"));
        AssertEquals(expected, ParseKeyword("foo\\bar", ~EscapeOperator));
        AssertEquals(expected, ParseKeyword("(foo\\bar)", ~EscapeOperator));
        AssertEquals(expected, ParseKeyword("\"foo\\bar\"", ~EscapeOperator));
    }

    public virtual void TestDisableWhitespace()
    {
        Query expected = new TermQuery(new Term("field", "foo foo"));
        AssertEquals(expected, ParseKeyword("foo foo", ~WhitespaceOperator));
        expected = new TermQuery(new Term("field", " foo foo\n "));
        AssertEquals(expected, ParseKeyword(" foo foo\n ", ~WhitespaceOperator));
        expected = new TermQuery(new Term("field", "\t\tfoo foo foo"));
        AssertEquals(expected, ParseKeyword("\t\tfoo foo foo", ~WhitespaceOperator));
    }

    public virtual void TestDisableFuzziness()
    {
        Query expected = new TermQuery(new Term("field", "foo~1"));
        AssertEquals(expected, ParseKeyword("foo~1", ~FuzzyOperator));
    }

    public virtual void TestDisableSlop()
    {
        PhraseQuery expectedPhrase = new PhraseQuery("field", "foo", "bar");
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(expectedPhrase, Occur.Must);
        expected.Add(new TermQuery(new Term("field", "~2")), Occur.Must);
        AssertEquals(expected.Build(), Parse("\"foo bar\"~2", ~NearOperator));
    }

    // we aren't supposed to barf on any input...
    public virtual void TestRandomQueries()
    {
        for (int i = 0; i < 1000; i++)
        {
            string query = TestUtil.RandomUnicodeString(Random());
            // no exception
            Parse(query);
            // no exception
            ParseKeyword(query, TestUtil.NextInt(Random(), 0, 1024));
        }
    }

    public virtual void TestRandomQueries2()
    {
        char[] chars = new char[]
        {
            'a',
            '1',
            '|',
            '&',
            ' ',
            '(',
            ')',
            '"',
            '-',
            '~'
        };
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < 1000; i++)
        {
            sb.SetLength(0);
            int queryLength = Random().NextInt(20);
            for (int j = 0; j < queryLength; j++)
            {
                sb.Append(chars[Random().NextInt(chars.Length)]);
            }

            // no exception
            Parse(sb.ToString());
            // no exception
            ParseKeyword(sb.ToString(), TestUtil.NextInt(Random(), 0, 1024));
        }
    }

    public virtual void TestStarBecomesMatchAll()
    {
        Query q = Parse("*");
        AssertEquals(q, MatchAllDocsQuery.Instance);
        q = Parse(" *   ");
        AssertEquals(q, MatchAllDocsQuery.Instance);
    }
}
