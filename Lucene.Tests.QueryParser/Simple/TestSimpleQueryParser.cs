using static Lucene.Queryparser.Simple.SimpleQueryParser;
using Lucene.Analysis;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Simple;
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
        parser.SetDefaultOperator(Occur.MUST);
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
        parser.SetDefaultOperator(Occur.MUST);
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
        FuzzyQuery fuzzy = new FuzzyQuery(new Term("field", "foo"), LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE);
        @bool.Add(fuzzy, Occur.MUST);
        @bool.Add(new TermQuery(new Term("field", "bar")), Occur.MUST);
        AssertEquals(@bool.Build(), Parse("foo~" + (LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE + 1) + " bar"));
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
        expectedBoolean.Add(pq, Occur.MUST);
        expectedBoolean.Add(new TermQuery(new Term("field", "baz")), Occur.MUST);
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
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.MUST);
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
        expected.Add(phrase1, Occur.MUST);
        expected.Add(phrase2, Occur.MUST);
        AssertEquals(expected.Build(), Parse("\"foo bar\"+\"star wars\""));
    }

    /// <summary>
    /// test some AND'd terms (just using whitespace)
    /// </summary>
    public virtual void TestANDImplicit()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.MUST);
        AssertEquals(expected.Build(), Parse("foo bar"));
    }

    /// <summary>
    /// test some OR'd terms
    /// </summary>
    public virtual void TestOR()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.SHOULD);
        AssertEquals(expected.Build(), Parse("foo|bar"));
        AssertEquals(expected.Build(), Parse("foo||bar"));
    }

    /// <summary>
    /// test some OR'd terms (just using whitespace)
    /// </summary>
    public virtual void TestORImplicit()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "bar")), Occur.SHOULD);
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
        expected.Add(phrase1, Occur.SHOULD);
        expected.Add(phrase2, Occur.SHOULD);
        AssertEquals(expected.Build(), Parse("\"foo bar\"|\"star wars\""));
    }

    /// <summary>
    /// test negated term
    /// </summary>
    public virtual void TestNOT()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), Occur.MUST_NOT);
        expected.Add(MatchAllDocsQuery.INSTANCE, Occur.SHOULD);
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
        MatchNoDocsQuery expected = MatchNoDocsQuery.INSTANCE;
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
        expected.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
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
        expected.Add(new TermQuery(new Term("field", "star")), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.SHOULD);
        AssertEquals(expected.Build(), Parse("star|wars"));
        AssertEquals(expected.Build(), Parse("     star |    wars   "));
        AssertEquals(expected.Build(), Parse("  |     star | + |   wars   "));
        AssertEquals(expected.Build(), Parse("  +     star | + +   wars   \\"));
    }

    public virtual void TestGarbageNOT()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.MUST_NOT);
        expected.Add(MatchAllDocsQuery.INSTANCE, Occur.SHOULD);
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
        expected.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.MUST);
        AssertEquals(expected.Build(), Parse("star wars empire"));
        AssertEquals(expected.Build(), Parse("star+wars + empire"));
        AssertEquals(expected.Build(), Parse(" | --star wars empire \n\\"));
    }

    public virtual void TestCompoundOr()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "star")), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "wars")), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        AssertEquals(expected.Build(), Parse("star|wars|empire"));
        AssertEquals(expected.Build(), Parse("star|wars | empire"));
        AssertEquals(expected.Build(), Parse(" | --star|wars|empire \n\\"));
    }

    public virtual void TestComplex00()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.SHOULD);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.SHOULD);
        expected.Add(inner.Build(), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.MUST);
        AssertEquals(expected.Build(), Parse("star|wars empire"));
        AssertEquals(expected.Build(), Parse("star|wars + empire"));
        AssertEquals(expected.Build(), Parse("star| + wars + ----empire |"));
    }

    public virtual void TestComplex01()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
        expected.Add(inner.Build(), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        AssertEquals(expected.Build(), Parse("star wars | empire"));
        AssertEquals(expected.Build(), Parse("star + wars|empire"));
        AssertEquals(expected.Build(), Parse("star + | wars | ----empire +"));
    }

    public virtual void TestComplex02()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
        expected.Add(inner.Build(), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "strikes")), Occur.SHOULD);
        AssertEquals(expected.Build(), Parse("star wars | empire | strikes"));
        AssertEquals(expected.Build(), Parse("star + wars|empire | strikes"));
        AssertEquals(expected.Build(), Parse("star + | wars | ----empire | + --strikes \\"));
    }

    public virtual void TestComplex03()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        BooleanQuery.Builder inner2 = new BooleanQuery.Builder();
        inner2.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        inner2.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
        inner.Add(inner2.Build(), Occur.SHOULD);
        inner.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        inner.Add(new TermQuery(new Term("field", "strikes")), Occur.SHOULD);
        expected.Add(inner.Build(), Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "back")), Occur.MUST);
        AssertEquals(expected.Build(), Parse("star wars | empire | strikes back"));
        AssertEquals(expected.Build(), Parse("star + wars|empire | strikes + back"));
        AssertEquals(expected.Build(), Parse("star + | wars | ----empire | + --strikes + | --back \\"));
    }

    public virtual void TestComplex04()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        BooleanQuery.Builder inner2 = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        inner.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
        inner2.Add(new TermQuery(new Term("field", "strikes")), Occur.MUST);
        inner2.Add(new TermQuery(new Term("field", "back")), Occur.MUST);
        expected.Add(inner.Build(), Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        expected.Add(inner2.Build(), Occur.SHOULD);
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
        inner1.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        inner1.Add(new TermQuery(new Term("field", "wars")), Occur.MUST);
        inner2.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        inner3.Add(new TermQuery(new Term("field", "strikes")), Occur.MUST);
        inner3.Add(new TermQuery(new Term("field", "back")), Occur.MUST);
        inner4.Add(new TermQuery(new Term("field", "jarjar")), Occur.MUST_NOT);
        inner4.Add(MatchAllDocsQuery.INSTANCE, Occur.SHOULD);
        inner3.Add(inner4.Build(), Occur.MUST);
        inner2.Add(inner3.Build(), Occur.SHOULD);
        expected.Add(inner1.Build(), Occur.SHOULD);
        expected.Add(inner2.Build(), Occur.SHOULD);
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
        expected.Add(new TermQuery(new Term("field", "star")), Occur.MUST);
        inner1.Add(new TermQuery(new Term("field", "wars")), Occur.SHOULD);
        inner3.Add(new TermQuery(new Term("field", "empire")), Occur.SHOULD);
        inner3.Add(new TermQuery(new Term("field", "strikes")), Occur.SHOULD);
        inner2.Add(inner3.Build(), Occur.MUST);
        inner2.Add(new TermQuery(new Term("field", "back")), Occur.MUST);
        inner2.Add(new TermQuery(new Term("field", "jar+|jar")), Occur.MUST);
        inner1.Add(inner2.Build(), Occur.SHOULD);
        expected.Add(inner1.Build(), Occur.MUST);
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
        expected.Add(field0, Occur.SHOULD);
        Query field1 = new TermQuery(new Term("field1", "foo"));
        field1 = new BoostQuery(field1, 10F);
        expected.Add(field1, Occur.SHOULD);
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
        foo.Add(field0, Occur.SHOULD);
        Query field1 = new TermQuery(new Term("field1", "foo"));
        field1 = new BoostQuery(field1, 10F);
        foo.Add(field1, Occur.SHOULD);
        expected.Add(foo.Build(), Occur.SHOULD);
        BooleanQuery.Builder bar = new BooleanQuery.Builder();
        field0 = new TermQuery(new Term("field0", "bar"));
        field0 = new BoostQuery(field0, 5F);
        bar.Add(field0, Occur.SHOULD);
        field1 = new TermQuery(new Term("field1", "bar"));
        field1 = new BoostQuery(field1, 10F);
        bar.Add(field1, Occur.SHOULD);
        expected.Add(bar.Build(), Occur.SHOULD);
        Analyzer analyzer = new MockAnalyzer(Random());
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, weights);
        AssertEquals(expected.Build(), parser.Parse("foo|bar"));
    }

    /// <summary>
    /// helper to parse a query with keyword analyzer across "field"
    /// </summary>
    private Query ParseKeyword(string text, int flags)
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false);
        SimpleQueryParser parser = new SimpleQueryParser(analyzer, Collections.SingletonMap("field", 1F), flags);
        return parser.Parse(text);
    }

    /// <summary>
    /// test the ability to enable/disable phrase operator
    /// </summary>
    public virtual void TestDisablePhrase()
    {
        Query expected = new TermQuery(new Term("field", "\"test\""));
        AssertEquals(expected, ParseKeyword("\"test\"", ~PHRASE_OPERATOR));
    }

    /// <summary>
    /// test the ability to enable/disable prefix operator
    /// </summary>
    public virtual void TestDisablePrefix()
    {
        Query expected = new TermQuery(new Term("field", "test*"));
        AssertEquals(expected, ParseKeyword("test*", ~PREFIX_OPERATOR));
    }

    /// <summary>
    /// test the ability to enable/disable AND operator
    /// </summary>
    public virtual void TestDisableAND()
    {
        Query expected = new TermQuery(new Term("field", "foo+bar"));
        AssertEquals(expected, ParseKeyword("foo+bar", ~AND_OPERATOR));
        expected = new TermQuery(new Term("field", "+foo+bar"));
        AssertEquals(expected, ParseKeyword("+foo+bar", ~AND_OPERATOR));
    }

    /// <summary>
    /// test the ability to enable/disable OR operator
    /// </summary>
    public virtual void TestDisableOR()
    {
        Query expected = new TermQuery(new Term("field", "foo|bar"));
        AssertEquals(expected, ParseKeyword("foo|bar", ~OR_OPERATOR));
        expected = new TermQuery(new Term("field", "|foo|bar"));
        AssertEquals(expected, ParseKeyword("|foo|bar", ~OR_OPERATOR));
    }

    /// <summary>
    /// test the ability to enable/disable NOT operator
    /// </summary>
    public virtual void TestDisableNOT()
    {
        Query expected = new TermQuery(new Term("field", "-foo"));
        AssertEquals(expected, ParseKeyword("-foo", ~NOT_OPERATOR));
    }

    /// <summary>
    /// test the ability to enable/disable precedence operators
    /// </summary>
    public virtual void TestDisablePrecedence()
    {
        Query expected = new TermQuery(new Term("field", "(foo)"));
        AssertEquals(expected, ParseKeyword("(foo)", ~PRECEDENCE_OPERATORS));
        expected = new TermQuery(new Term("field", ")foo("));
        AssertEquals(expected, ParseKeyword(")foo(", ~PRECEDENCE_OPERATORS));
    }

    /// <summary>
    /// test the ability to enable/disable escape operators
    /// </summary>
    public virtual void TestDisableEscape()
    {
        Query expected = new TermQuery(new Term("field", "foo\\bar"));
        AssertEquals(expected, ParseKeyword("foo\\bar", ~ESCAPE_OPERATOR));
        AssertEquals(expected, ParseKeyword("(foo\\bar)", ~ESCAPE_OPERATOR));
        AssertEquals(expected, ParseKeyword("\"foo\\bar\"", ~ESCAPE_OPERATOR));
    }

    public virtual void TestDisableWhitespace()
    {
        Query expected = new TermQuery(new Term("field", "foo foo"));
        AssertEquals(expected, ParseKeyword("foo foo", ~WHITESPACE_OPERATOR));
        expected = new TermQuery(new Term("field", " foo foo\n "));
        AssertEquals(expected, ParseKeyword(" foo foo\n ", ~WHITESPACE_OPERATOR));
        expected = new TermQuery(new Term("field", "\t\tfoo foo foo"));
        AssertEquals(expected, ParseKeyword("\t\tfoo foo foo", ~WHITESPACE_OPERATOR));
    }

    public virtual void TestDisableFuzziness()
    {
        Query expected = new TermQuery(new Term("field", "foo~1"));
        AssertEquals(expected, ParseKeyword("foo~1", ~FUZZY_OPERATOR));
    }

    public virtual void TestDisableSlop()
    {
        PhraseQuery expectedPhrase = new PhraseQuery("field", "foo", "bar");
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(expectedPhrase, Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "~2")), Occur.MUST);
        AssertEquals(expected.Build(), Parse("\"foo bar\"~2", ~NEAR_OPERATOR));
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
        AssertEquals(q, MatchAllDocsQuery.INSTANCE);
        q = Parse(" *   ");
        AssertEquals(q, MatchAllDocsQuery.INSTANCE);
    }
}