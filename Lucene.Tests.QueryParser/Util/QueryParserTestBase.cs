using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queryparser.Classic;
using Lucene.Queryparser.Flexible.Standard;
using Lucene.Search;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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

namespace Lucene.Queryparser.Util;
public abstract class QueryParserTestBase : LuceneTestCase
{
    public static Analyzer qpAnalyzer;
    public QueryParserTestBase()
    {
        qpAnalyzer = new QPTestAnalyzer();
    }



    public sealed class QPTestFilter : TokenFilter
    {
        internal CharTermAttribute termAtt;
        internal OffsetAttribute offsetAtt;
        /// <summary>
        /// Filter which discards the token 'stop' and which expands the token 'phrase' into 'phrase1
        /// phrase2'
        /// </summary>
        public QPTestFilter(TokenStream @in) : base(@in)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        }

        internal bool inPhrase = false;
        internal int savedStart = 0, savedEnd = 0;
        public override bool IncrementToken()
        {
            if (inPhrase)
            {
                inPhrase = false;
                ClearAttributes();
                termAtt.Append("phrase2");
                offsetAtt.SetOffset(savedStart, savedEnd);
                return true;
            }
            else
                while (input.IncrementToken())
                {
                    if (termAtt.ToString().Equals("phrase"))
                    {
                        inPhrase = true;
                        savedStart = offsetAtt.StartOffset();
                        savedEnd = offsetAtt.EndOffset();
                        termAtt.SetEmpty().Append("phrase1");
                        offsetAtt.SetOffset(savedStart, savedEnd);
                        return true;
                    }
                    else if (!termAtt.ToString().Equals("stop"))
                        return true;
                }

            return false;
        }
    }

    public sealed class QPTestAnalyzer : Analyzer
    {
        /// <summary>
        /// Filters MockTokenizer with StopFilter.
        /// </summary>
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, new QPTestFilter(tokenizer));
        }
    }

    private int originalMaxClauses;
    private string defaultField = "field";
    protected virtual string GetDefaultField()
    {
        return defaultField;
    }

    protected virtual void SetDefaultField(string defaultField)
    {
        this.defaultField = defaultField;
    }

    public override void SetUp()
    {
        base.SetUp();
        originalMaxClauses = IndexSearcher.GetMaxClauseCount();
    }

    public abstract CommonQueryParserConfiguration GetParserConfig(Analyzer a);
    public abstract void SetDefaultOperatorOR(CommonQueryParserConfiguration cqpC);
    public abstract void SetDefaultOperatorAND(CommonQueryParserConfiguration cqpC);
    public abstract void SetAutoGeneratePhraseQueries(CommonQueryParserConfiguration cqpC, bool value);
    public abstract void SetDateResolution(CommonQueryParserConfiguration cqpC, ICharSequence field, DateTools.Resolution value);
    public abstract Query GetQuery(string query, CommonQueryParserConfiguration cqpC);
    public abstract Query GetQuery(string query, Analyzer a);
    public abstract bool IsQueryParserException(Exception exception);
    public virtual Query GetQuery(string query)
    {
        return GetQuery(query, (Analyzer)(null));
    }

    public virtual void AssertQueryEquals(string query, Analyzer a, string result)
    {
        Query q = GetQuery(query, a);
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertMatchNoDocsQuery(string queryString, Analyzer a)
    {
        AssertMatchNoDocsQuery(GetQuery(queryString, a));
    }

    public virtual void AssertMatchNoDocsQuery(Query query)
    {
        if (query is MatchNoDocsQuery)
        {
        }
        else if (query is BooleanQuery && ((BooleanQuery)(query)).Clauses().Count == 0)
        {
        }
        else
        {
            Fail("expected MatchNoDocsQuery or an empty BooleanQuery but got: " + query);
        }
    }

    public virtual void AssertQueryEquals(CommonQueryParserConfiguration cqpC, string field, string query, string result)
    {
        Query q = GetQuery(query, cqpC);
        string s = q.ToString(field);
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertEscapedQueryEquals(string query, Analyzer a, string result)
    {
        string escapedQuery = QueryParserBase.Escape(query);
        if (!escapedQuery.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + escapedQuery + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertWildcardQueryEquals(string query, string result, bool allowLeadingWildcard)
    {
        CommonQueryParserConfiguration cqpC = GetParserConfig(null);
        cqpC.SetAllowLeadingWildcard(allowLeadingWildcard);
        Query q = GetQuery(query, cqpC);
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("WildcardQuery /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertWildcardQueryEquals(string query, string result)
    {
        AssertWildcardQueryEquals(query, result, false);
    }

    public virtual Query GetQueryDOA(string query, Analyzer a)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        CommonQueryParserConfiguration qp = GetParserConfig(a);
        SetDefaultOperatorAND(qp);
        return GetQuery(query, qp);
    }

    public virtual void AssertQueryEqualsDOA(string query, Analyzer a, string result)
    {
        Query q = GetQueryDOA(query, a);
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void TestCJK()
    {
        // Test Ideographic Space - As wide as a CJK character cell (fullwidth)
        // used google to translate the word "term" to japanese -> 用語
        AssertQueryEquals("term　term　term", null, "term term term");
        AssertQueryEquals("用語　用語　用語", null, "用語 用語 用語");
    }

    // individual CJK chars as terms, like StandardAnalyzer
    protected class SimpleCJKTokenizer : Tokenizer
    {
        private CharTermAttribute termAtt;
        public SimpleCJKTokenizer() : base()
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            int ch = input.Read();
            if (ch < 0)
                return false;
            ClearAttributes();
            termAtt.SetEmpty().Append((char)(ch));
            return true;
        }
    }

    private class SimpleCJKAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new SimpleCJKTokenizer());
        }
    }

    public virtual void TestCJKTerm()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "国")), BooleanClause.Occur.SHOULD);
        AssertEquals(expected.Build(), GetQuery("中国", analyzer));
    }

    public virtual void TestCJKBoostedTerm()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        BooleanQuery.Builder expectedB = new BooleanQuery.Builder();
        expectedB.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.SHOULD);
        expectedB.Add(new TermQuery(new Term("field", "国")), BooleanClause.Occur.SHOULD);
        Query expected = expectedB.Build();
        expected = new BoostQuery(expected, 0.5F);
        AssertEquals(expected, GetQuery("中国^0.5", analyzer));
    }

    public virtual void TestCJKPhrase()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        PhraseQuery expected = new PhraseQuery("field", "中", "国");
        AssertEquals(expected, GetQuery("\"中国\"", analyzer));
    }

    public virtual void TestCJKBoostedPhrase()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        Query expected = new PhraseQuery("field", "中", "国");
        expected = new BoostQuery(expected, 0.5F);
        AssertEquals(expected, GetQuery("\"中国\"^0.5", analyzer));
    }

    public virtual void TestCJKSloppyPhrase()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        PhraseQuery expected = new PhraseQuery(3, "field", "中", "国");
        AssertEquals(expected, GetQuery("\"中国\"~3", analyzer));
    }

    public virtual void TestAutoGeneratePhraseQueriesOn()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        PhraseQuery expected = new PhraseQuery("field", "中", "国");
        CommonQueryParserConfiguration qp = GetParserConfig(analyzer);
        if (qp is QueryParser)
        {
            // Always true, since TestStandardQP overrides this method
            // LUCENE-7533
            ((QueryParser)(qp)).SetSplitOnWhitespace(true);
        }

        SetAutoGeneratePhraseQueries(qp, true);
        AssertEquals(expected, GetQuery("中国", qp));
    }

    public virtual void TestSimple()
    {
        AssertQueryEquals("term term term", null, "term term term");
        AssertQueryEquals("türm term term", new MockAnalyzer(Random()), "türm term term");
        AssertQueryEquals("ümlaut", new MockAnalyzer(Random()), "ümlaut");
        AssertQueryEquals("a AND b", null, "+a +b");
        AssertQueryEquals("(a AND b)", null, "+a +b");
        AssertQueryEquals("c OR (a AND b)", null, "c (+a +b)");
        AssertQueryEquals("a AND NOT b", null, "+a -b");
        AssertQueryEquals("a AND -b", null, "+a -b");
        AssertQueryEquals("a AND !b", null, "+a -b");
        AssertQueryEquals("a && b", null, "+a +b");
        AssertQueryEquals("a OR b", null, "a b");
        AssertQueryEquals("a || b", null, "a b");
        AssertQueryEquals("a OR !b", null, "a -b");
        //    assertQueryEquals("a OR ! b", null, "a -b");
        AssertQueryEquals("a OR -b", null, "a -b");
        AssertQueryEquals("+term -term term", null, "+term -term term");
        AssertQueryEquals("foo:term AND field:anotherTerm", null, "+foo:term +anotherterm");
        AssertQueryEquals("term AND \"phrase phrase\"", null, "+term +\"phrase phrase\"");
        AssertQueryEquals("\"hello there\"", null, "\"hello there\"");
        AssertTrue(GetQuery("a AND b") is BooleanQuery);
        AssertTrue(GetQuery("hello") is TermQuery);
        AssertTrue(GetQuery("\"hello there\"") is PhraseQuery);
        AssertQueryEquals("germ term^2.0", null, "germ (term)^2.0");
        AssertQueryEquals("(term)^2.0", null, "(term)^2.0");
        AssertQueryEquals("(germ term)^2.0", null, "(germ term)^2.0");
        AssertQueryEquals("term^2.0", null, "(term)^2.0");
        AssertQueryEquals("term^2", null, "(term)^2.0");
        AssertQueryEquals("\"germ term\"^2.0", null, "(\"germ term\")^2.0");
        AssertQueryEquals("\"term germ\"^2", null, "(\"term germ\")^2.0");
        AssertQueryEquals("(foo OR bar) AND (baz OR boo)", null, "+(foo bar) +(baz boo)");
        AssertQueryEquals("((a OR b) AND NOT c) OR d", null, "(+(a b) -c) d");
        AssertQueryEquals("+(apple \"steve jobs\") -(foo bar baz)", null, "+(apple \"steve jobs\") -(foo bar baz)");
        AssertQueryEquals("+title:(dog OR cat) -author:\"bob dole\"", null, "+(title:dog title:cat) -author:\"bob dole\"");
    }

    public abstract void TestDefaultOperator();
    public virtual void TestOperatorVsWhitespace()
    {
        // LUCENE-2566
        // +,-,! should be directly adjacent to operand (i.e. not separated by whitespace) to be treated
        // as an operator
        Analyzer a = new AnonymousAnalyzer();
        AssertQueryEquals("a - b", a, "a - b");
        AssertQueryEquals("a + b", a, "a + b");
        AssertQueryEquals("a ! b", a, "a ! b");
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, false));
        }
    }

    public virtual void TestPunct()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("a&b", a, "a&b");
        AssertQueryEquals("a&&b", a, "a&&b");
        AssertQueryEquals(".NET", a, ".NET");
    }

    public virtual void TestSlop()
    {
        AssertQueryEquals("\"term germ\"~2", null, "\"term germ\"~2");
        AssertQueryEquals("\"term germ\"~2 flork", null, "\"term germ\"~2 flork");
        AssertQueryEquals("\"term\"~2", null, "term");
        AssertQueryEquals("\" \"~2 germ", null, "germ");
        AssertQueryEquals("\"term germ\"~2^2", null, "(\"term germ\"~2)^2.0");
    }

    public virtual void TestNumber()
    {
        // The numbers go away because SimpleAnalyzer ignores them
        AssertMatchNoDocsQuery("3", null);
        AssertQueryEquals("term 1.0 1 2", null, "term");
        AssertQueryEquals("term term1 term2", null, "term term term");
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true);
        AssertQueryEquals("3", a, "3");
        AssertQueryEquals("term 1.0 1 2", a, "term 1.0 1 2");
        AssertQueryEquals("term term1 term2", a, "term term1 term2");
    }

    public virtual void TestWildcard()
    {
        AssertQueryEquals("term*", null, "term*");
        AssertQueryEquals("term*^2", null, "(term*)^2.0");
        AssertQueryEquals("term~", null, "term~2");
        AssertQueryEquals("term~1", null, "term~1");
        AssertQueryEquals("term~0.7", null, "term~1");
        AssertQueryEquals("term~^3", null, "(term~2)^3.0");
        AssertQueryEquals("term*germ", null, "term*germ");
        AssertQueryEquals("term*germ^3", null, "(term*germ)^3.0");
        AssertTrue(GetQuery("term*") is PrefixQuery);
        AssertTrue(GetQuery("term*^2") is BoostQuery);
        AssertTrue(((BoostQuery)(GetQuery("term*^2"))).GetQuery() is PrefixQuery);
        AssertTrue(GetQuery("term~") is FuzzyQuery);
        AssertTrue(GetQuery("term~0.7") is FuzzyQuery);
        FuzzyQuery fq = (FuzzyQuery)(GetQuery("term~0.7"));
        AssertEquals(1, fq.GetMaxEdits());
        AssertEquals(FuzzyQuery.defaultPrefixLength, fq.GetPrefixLength());
        fq = (FuzzyQuery)(GetQuery("term~"));
        AssertEquals(2, fq.GetMaxEdits());
        AssertEquals(FuzzyQuery.defaultPrefixLength, fq.GetPrefixLength());
        // value > 1, throws exception
        AssertParseException("term~1.1");
        AssertTrue(GetQuery("term*germ") is WildcardQuery);
        /* Tests to see that wild card terms are (or are not) properly
         * lower-cased with parser configuration
         */
        // First prefix queries:
        // by default, convert to lowercase:
        AssertWildcardQueryEquals("Term*", "term*");
        // explicitly set lowercase:
        AssertWildcardQueryEquals("term*", "term*");
        AssertWildcardQueryEquals("Term*", "term*");
        AssertWildcardQueryEquals("TERM*", "term*");
        // Then 'full' wildcard queries:
        // by default, convert to lowercase:
        AssertWildcardQueryEquals("Te?m", "te?m");
        // explicitly set lowercase:
        AssertWildcardQueryEquals("te?m", "te?m");
        AssertWildcardQueryEquals("Te?m", "te?m");
        AssertWildcardQueryEquals("TE?M", "te?m");
        AssertWildcardQueryEquals("Te?m*gerM", "te?m*germ");
        //  Fuzzy queries:
        AssertWildcardQueryEquals("Term~", "term~2");
        //  Range queries:
        AssertWildcardQueryEquals("[A TO C]", "[a TO c]");
        // Test suffix queries: first disallow
        Exception ex = ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            AssertWildcardQueryEquals("*Term", "*term", false);
        }));
        AssertTrue(IsQueryParserException(ex));
        ex = ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            AssertWildcardQueryEquals("?Term", "?term");
        }));
        AssertTrue(IsQueryParserException(ex));
        // Test suffix queries: then allow
        AssertWildcardQueryEquals("*Term", "*term", true);
        AssertWildcardQueryEquals("?Term", "?term", true);
    }

    public virtual void TestLeadingWildcardType()
    {
        CommonQueryParserConfiguration cqpC = GetParserConfig(null);
        cqpC.SetAllowLeadingWildcard(true);
        AssertEquals(typeof(WildcardQuery), GetQuery("t*erm*", cqpC).GetType());
        AssertEquals(typeof(WildcardQuery), GetQuery("?term*", cqpC).GetType());
        AssertEquals(typeof(WildcardQuery), GetQuery("*term*", cqpC).GetType());
    }

    public virtual void TestQPA()
    {
        AssertQueryEquals("term term^3.0 term", qpAnalyzer, "term (term)^3.0 term");
        AssertQueryEquals("term stop^3.0 term", qpAnalyzer, "term term");
        AssertQueryEquals("term term term", qpAnalyzer, "term term term");
        AssertQueryEquals("term +stop term", qpAnalyzer, "term term");
        AssertQueryEquals("term -stop term", qpAnalyzer, "term term");
        AssertQueryEquals("drop AND (stop) AND roll", qpAnalyzer, "+drop +roll");
        AssertQueryEquals("term +(stop) term", qpAnalyzer, "term term");
        AssertQueryEquals("term -(stop) term", qpAnalyzer, "term term");
        AssertQueryEquals("drop AND stop AND roll", qpAnalyzer, "+drop +roll");
        // TODO: Re-enable once flexible standard parser gets multi-word synonym support
        //    assertQueryEquals("term phrase term", qpAnalyzer,
        //                      "term phrase1 phrase2 term");
        AssertQueryEquals("term AND NOT phrase term", qpAnalyzer, "+term -(phrase1 phrase2) term");
        AssertMatchNoDocsQuery("stop^3", qpAnalyzer);
        AssertMatchNoDocsQuery("stop", qpAnalyzer);
        AssertMatchNoDocsQuery("(stop)^3", qpAnalyzer);
        AssertMatchNoDocsQuery("((stop))^3", qpAnalyzer);
        AssertMatchNoDocsQuery("(stop^3)", qpAnalyzer);
        AssertMatchNoDocsQuery("((stop)^3)", qpAnalyzer);
        AssertMatchNoDocsQuery("(stop)", qpAnalyzer);
        AssertMatchNoDocsQuery("((stop))", qpAnalyzer);
        AssertTrue(GetQuery("term term term", qpAnalyzer) is BooleanQuery);
        AssertTrue(GetQuery("term +stop", qpAnalyzer) is TermQuery);
        CommonQueryParserConfiguration cqpc = GetParserConfig(qpAnalyzer);
        SetDefaultOperatorAND(cqpc);
        // TODO: Re-enable once flexible standard parser gets multi-word synonym support
        //    assertQueryEquals(cqpc, "field", "term phrase term",
        //        "+term +phrase1 +phrase2 +term");
        AssertQueryEquals(cqpc, "field", "phrase", "+phrase1 +phrase2");
    }

    public virtual void TestRange()
    {
        AssertQueryEquals("[ a TO z]", null, "[a TO z]");
        AssertQueryEquals("[ a TO z}", null, "[a TO z}");
        AssertQueryEquals("{ a TO z]", null, "{a TO z]");
        AssertEquals(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, ((TermRangeQuery)(GetQuery("[ a TO z]"))).GetRewriteMethod());
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true));
        qp.SetMultiTermRewriteMethod(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        AssertEquals(MultiTermQuery.SCORING_BOOLEAN_REWRITE, ((TermRangeQuery)(GetQuery("[ a TO z]", qp))).GetRewriteMethod());
        // test open ranges
        AssertQueryEquals("[ a TO * ]", null, "[a TO *]");
        AssertQueryEquals("[ * TO z ]", null, "[* TO z]");
        AssertQueryEquals("[ * TO * ]", null, "[* TO *]");
        // mixing exclude and include bounds
        AssertQueryEquals("{ a TO z ]", null, "{a TO z]");
        AssertQueryEquals("[ a TO z }", null, "[a TO z}");
        AssertQueryEquals("{ a TO * ]", null, "{a TO *]");
        AssertQueryEquals("[ * TO z }", null, "[* TO z}");
        AssertQueryEquals("[ a TO z ]", null, "[a TO z]");
        AssertQueryEquals("{ a TO z}", null, "{a TO z}");
        AssertQueryEquals("{ a TO z }", null, "{a TO z}");
        AssertQueryEquals("{ a TO z }^2.0", null, "({a TO z})^2.0");
        AssertQueryEquals("[ a TO z] OR bar", null, "[a TO z] bar");
        AssertQueryEquals("[ a TO z] AND bar", null, "+[a TO z] +bar");
        AssertQueryEquals("( bar blar { a TO z}) ", null, MultiTermGroup("bar blar") + " {a TO z}");
        AssertQueryEquals("gack ( bar blar { a TO z}) ", null, "gack (" + MultiTermGroup("bar blar") + " {a TO z})");
        AssertQueryEquals("[* TO Z]", null, "[* TO z]");
        AssertQueryEquals("[A TO *]", null, "[a TO *]");
        AssertQueryEquals("[* TO *]", null, "[* TO *]");
    }

    protected virtual string MultiTermGroup(string str)
    {
        return str;
    }

    public virtual void TestRangeWithPhrase()
    {
        AssertQueryEquals("[\\* TO \"*\"]", null, "[\\* TO \\*]");
        AssertQueryEquals("[\"*\" TO *]", null, "[\\* TO *]");
    }

    public virtual void TestRangeQueryEndpointTO()
    {
        Analyzer a = new MockAnalyzer(Random());
        AssertQueryEquals("[to TO to]", a, "[to TO to]");
        AssertQueryEquals("[to TO TO]", a, "[to TO to]");
        AssertQueryEquals("[TO TO to]", a, "[to TO to]");
        AssertQueryEquals("[TO TO TO]", a, "[to TO to]");
        AssertQueryEquals("[\"TO\" TO \"TO\"]", a, "[to TO to]");
        AssertQueryEquals("[\"TO\" TO TO]", a, "[to TO to]");
        AssertQueryEquals("[TO TO \"TO\"]", a, "[to TO to]");
        AssertQueryEquals("[to TO xx]", a, "[to TO xx]");
        AssertQueryEquals("[\"TO\" TO xx]", a, "[to TO xx]");
        AssertQueryEquals("[TO TO xx]", a, "[to TO xx]");
        AssertQueryEquals("[xx TO to]", a, "[xx TO to]");
        AssertQueryEquals("[xx TO \"TO\"]", a, "[xx TO to]");
        AssertQueryEquals("[xx TO TO]", a, "[xx TO to]");
    }

    public virtual void TestRangeQueryRequiresTO()
    {
        Analyzer a = new MockAnalyzer(Random());
        AssertQueryEquals("{A TO B}", a, "{a TO b}");
        AssertQueryEquals("[A TO B}", a, "[a TO b}");
        AssertQueryEquals("{A TO B]", a, "{a TO b]");
        AssertQueryEquals("[A TO B]", a, "[a TO b]");
        if(this is TestQueryParser)
        {
            TestRangeQueryRequiresTOExceptions<Lucene.Queryparser.Classic.ParseException>(typeof(Lucene.Queryparser.Classic.ParseException));
        }
        else
        {
            throw new NotImplementedException();
            //TestRangeQueryRequiresTOExceptions<Lucene.Queryparser.Classic.ParseException>(typeof(Lucene.Queryparser.Flexible.Standard.ParseException));
        }
    }
    public void TestRangeQueryRequiresTOExceptions<T>(Type exceptionClass)
        where T: Exception
    {

        ExpectThrows<T>(exceptionClass, (() => GetQuery("[A B}")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("{A B]")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("[A B]")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("{TO B}")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("[TO B}")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("{TO B]")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("[TO B]")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("{A TO}")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("[A TO}")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("{A TO]")));
        ExpectThrows<T>(exceptionClass, (() => GetQuery("[A TO]")));
    }

    private string EscapeDateString(string s)
    {
        if (s.IndexOf(' ') > -1)
        {
            return "\"" + s + "\"";
        }
        else
        {
            return s;
        }
    }

    /// <summary>
    /// for testing DateTools support
    /// </summary>
    private string GetDate(string s, DateTools.Resolution resolution)
    {
        // we use the default Locale since LuceneTestCase randomizes it

        string df = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
        return GetDate(DateTime.ParseExact(s, df, System.Globalization.CultureInfo.CurrentCulture), resolution);
    }

    /// <summary>
    /// for testing DateTools support
    /// </summary>
    private string GetDate(DateTime d, DateTools.Resolution resolution)
    {
        return DateTools.DateToString(d, resolution);
    }

    private string GetLocalizedDate(int year, int month, int day)
    {
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        string df = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
        Calendar calendar = new GregorianCalendar(System.Globalization.CultureInfo.CurrentCulture, Locale.GetDefault());
        calendar.Clear();
        calendar.Set(year, month, day);
        calendar[Calendar.HOUR_OF_DAY] = 23;
        calendar[Calendar.MINUTE] = 59;
        calendar[Calendar.SECOND] = 59;
        calendar[Calendar.MILLISECOND] = 999;
        return calendar.GetTime().ToString(df);
    }

    public virtual void TestDateRange()
    {
        string startDate = GetLocalizedDate(2002, 1, 1);
        string endDate = GetLocalizedDate(2002, 1, 4);
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        Calendar endDateExpected = new GregorianCalendar(System.Globalization.CultureInfo.CurrentCulture, Locale.GetDefault());
        endDateExpected.Clear();
        endDateExpected.Set(2002, 1, 4, 23, 59, 59);
        endDateExpected[Calendar.MILLISECOND] = 999;
        string defaultField = "default";
        string monthField = "month";
        string hourField = "hour";
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        CommonQueryParserConfiguration qp = GetParserConfig(a);
        // set a field specific date resolution
        SetDateResolution(qp, CharBuffer.Wrap(monthField), DateTools.Resolution.MONTH);
        // set default date resolution to MILLISECOND
        qp.SetDateResolution(DateTools.Resolution.MILLISECOND);
        // set second field specific date resolution
        SetDateResolution(qp, CharBuffer.Wrap(hourField), DateTools.Resolution.HOUR);
        // for this field no field specific date resolution has been set,
        // so verify if the default resolution is used
        AssertDateRangeQueryEquals(qp, defaultField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.MILLISECOND);
        // verify if field specific date resolutions are used for these two fields
        AssertDateRangeQueryEquals(qp, monthField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.MONTH);
        AssertDateRangeQueryEquals(qp, hourField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.HOUR);
    }

    public virtual void AssertDateRangeQueryEquals(CommonQueryParserConfiguration cqpC, string field, string startDate, string endDate, DateTime endDateInclusive, DateTools.Resolution resolution)
    {
        AssertQueryEquals(cqpC, field, field + ":[" + EscapeDateString(startDate) + " TO " + EscapeDateString(endDate) + "]", "[" + GetDate(startDate, resolution) + " TO " + GetDate(endDateInclusive, resolution) + "]");
        AssertQueryEquals(cqpC, field, field + ":{" + EscapeDateString(startDate) + " TO " + EscapeDateString(endDate) + "}", "{" + GetDate(startDate, resolution) + " TO " + GetDate(endDate, resolution) + "}");
    }

    public virtual void TestEscaped()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("\\a", a, "a");
        AssertQueryEquals("a\\-b:c", a, "a-b:c");
        AssertQueryEquals("a\\+b:c", a, "a+b:c");
        AssertQueryEquals("a\\:b:c", a, "a:b:c");
        AssertQueryEquals("a\\\\b:c", a, "a\\b:c");
        AssertQueryEquals("a:b\\-c", a, "a:b-c");
        AssertQueryEquals("a:b\\+c", a, "a:b+c");
        AssertQueryEquals("a:b\\:c", a, "a:b:c");
        AssertQueryEquals("a:b\\\\c", a, "a:b\\c");
        AssertQueryEquals("a:b\\-c*", a, "a:b-c*");
        AssertQueryEquals("a:b\\+c*", a, "a:b+c*");
        AssertQueryEquals("a:b\\:c*", a, "a:b:c*");
        AssertQueryEquals("a:b\\\\c*", a, "a:b\\c*");
        AssertQueryEquals("a:b\\-c~", a, "a:b-c~2");
        AssertQueryEquals("a:b\\+c~", a, "a:b+c~2");
        AssertQueryEquals("a:b\\:c~", a, "a:b:c~2");
        AssertQueryEquals("a:b\\\\c~", a, "a:b\\c~2");
        AssertQueryEquals("[ a\\- TO a\\+ ]", null, "[a- TO a+]");
        AssertQueryEquals("[ a\\: TO a\\~ ]", null, "[a: TO a~]");
        AssertQueryEquals("[ a\\\\ TO a\\* ]", null, "[a\\ TO a*]");
        AssertQueryEquals("[\"c\\:\\\\temp\\\\\\~foo0.txt\" TO \"c\\:\\\\temp\\\\\\~foo9.txt\"]", a, "[c:\\temp\\~foo0.txt TO c:\\temp\\~foo9.txt]");
        AssertQueryEquals("a\\\\\\+b", a, "a\\+b");
        AssertQueryEquals("a \\\"b c\\\" d", a, "a \"b c\" d");
        AssertQueryEquals("\"a \\\"b c\\\" d\"", a, "\"a \"b c\" d\"");
        AssertQueryEquals("\"a \\+b c d\"", a, "\"a +b c d\"");
        AssertQueryEquals("c\\:\\\\temp\\\\\\~foo.txt", a, "c:\\temp\\~foo.txt");
        // there must be a character after the escape char
        AssertParseException("XY\\");
        // test unicode escaping
        AssertQueryEquals("a\\u0062c", a, "abc");
        AssertQueryEquals("XY\\u005a", a, "XYZ");
        AssertQueryEquals("XY\\u005A", a, "XYZ");
        AssertQueryEquals("\"a \\\\\\u0028\\u0062\\\" c\"", a, "\"a \\(b\" c\"");
        // test non-hex character in escaped unicode sequence
        AssertParseException("XY\\u005G");
        // test incomplete escaped unicode sequence
        AssertParseException("XY\\u005");
        // Tests bug LUCENE-800
        AssertQueryEquals("(item:\\\\ item:ABCD\\\\)", a, "item:\\ item:ABCD\\");
        // unmatched closing parenthesis
        AssertParseException("(item:\\\\ item:ABCD\\\\))");
        AssertQueryEquals("\\*", a, "*");
        // escaped backslash
        AssertQueryEquals("\\\\", a, "\\");
        // a backslash must always be escaped
        AssertParseException("\\");
        // LUCENE-1189
        AssertQueryEquals("(\"a\\\\\") or (\"b\")", a, "a\\ or b");
    }

    public virtual void TestEscapedVsQuestionMarkAsWildcard()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("a:b\\-?c", a, "a:b\\-?c");
        AssertQueryEquals("a:b\\+?c", a, "a:b\\+?c");
        AssertQueryEquals("a:b\\:?c", a, "a:b\\:?c");
        AssertQueryEquals("a:b\\\\?c", a, "a:b\\\\?c");
    }

    public virtual void TestQueryStringEscaping()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertEscapedQueryEquals("a-b:c", a, "a\\-b\\:c");
        AssertEscapedQueryEquals("a+b:c", a, "a\\+b\\:c");
        AssertEscapedQueryEquals("a:b:c", a, "a\\:b\\:c");
        AssertEscapedQueryEquals("a\\b:c", a, "a\\\\b\\:c");
        AssertEscapedQueryEquals("a:b-c", a, "a\\:b\\-c");
        AssertEscapedQueryEquals("a:b+c", a, "a\\:b\\+c");
        AssertEscapedQueryEquals("a:b:c", a, "a\\:b\\:c");
        AssertEscapedQueryEquals("a:b\\c", a, "a\\:b\\\\c");
        AssertEscapedQueryEquals("a:b-c*", a, "a\\:b\\-c\\*");
        AssertEscapedQueryEquals("a:b+c*", a, "a\\:b\\+c\\*");
        AssertEscapedQueryEquals("a:b:c*", a, "a\\:b\\:c\\*");
        AssertEscapedQueryEquals("a:b\\\\c*", a, "a\\:b\\\\\\\\c\\*");
        AssertEscapedQueryEquals("a:b-?c", a, "a\\:b\\-\\?c");
        AssertEscapedQueryEquals("a:b+?c", a, "a\\:b\\+\\?c");
        AssertEscapedQueryEquals("a:b:?c", a, "a\\:b\\:\\?c");
        AssertEscapedQueryEquals("a:b?c", a, "a\\:b\\?c");
        AssertEscapedQueryEquals("a:b-c~", a, "a\\:b\\-c\\~");
        AssertEscapedQueryEquals("a:b+c~", a, "a\\:b\\+c\\~");
        AssertEscapedQueryEquals("a:b:c~", a, "a\\:b\\:c\\~");
        AssertEscapedQueryEquals("a:b\\c~", a, "a\\:b\\\\c\\~");
        AssertEscapedQueryEquals("[ a - TO a+ ]", null, "\\[ a \\- TO a\\+ \\]");
        AssertEscapedQueryEquals("[ a : TO a~ ]", null, "\\[ a \\: TO a\\~ \\]");
        AssertEscapedQueryEquals("[ a\\ TO a* ]", null, "\\[ a\\\\ TO a\\* \\]");
        // LUCENE-881
        AssertEscapedQueryEquals("|| abc ||", a, "\\|\\| abc \\|\\|");
        AssertEscapedQueryEquals("&& abc &&", a, "\\&\\& abc \\&\\&");
    }

    public virtual void TestTabNewlineCarriageReturn()
    {
        AssertQueryEqualsDOA("+weltbank +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \n +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\r+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\r\n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r\n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r\n +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r \n +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\t+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \t+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \t +worlbank", null, "+weltbank +worlbank");
    }

    public virtual void TestSimpleDAO()
    {
        AssertQueryEqualsDOA("term term term", null, "+term +term +term");
        AssertQueryEqualsDOA("term +term term", null, "+term +term +term");
        AssertQueryEqualsDOA("term term +term", null, MultiTermGroupDAO("+term +term") + " +term");
        AssertQueryEqualsDOA("term +term +term", null, "+term +term +term");
        AssertQueryEqualsDOA("-term term term", null, "-term " + MultiTermGroupDAO("+term +term"));
    }

    protected virtual string MultiTermGroupDAO(string str)
    {
        return str;
    }

    public virtual void TestBoost()
    {
        CharacterRunAutomaton stopWords = new CharacterRunAutomaton(Automata.MakeString("on"));
        Analyzer oneStopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, stopWords);
        CommonQueryParserConfiguration qp = GetParserConfig(oneStopAnalyzer);
        Query q = GetQuery("on^1.0", qp);
        AssertNotNull(q);
        q = GetQuery("\"hello\"^2.0", qp);
        AssertNotNull(q);
        AssertEquals(((BoostQuery)(q)).GetBoost(), (float)(2.0), (float)(0.5));
        q = GetQuery("hello^2.0", qp);
        AssertNotNull(q);
        AssertEquals(((BoostQuery)(q)).GetBoost(), (float)(2.0), (float)(0.5));
        q = GetQuery("\"on\"^1.0", qp);
        AssertNotNull(q);
        Analyzer a2 = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET);
        CommonQueryParserConfiguration qp2 = GetParserConfig(a2);
        q = GetQuery("the^3", qp2);
        // "the" is a stop word so the result is an empty query:
        AssertNotNull(q);
        AssertMatchNoDocsQuery(q);
        AssertFalse(q is BoostQuery);
    }

    public virtual void AssertParseException(string queryString)
    {
        try
        {
            GetQuery(queryString);
        }
        catch (Exception expected)
        {
            if (IsQueryParserException(expected))
            {
                return;
            }
        }

        Fail("ParseException expected, not thrown");
    }

    public virtual void AssertParseException(string queryString, Analyzer a)
    {
        try
        {
            GetQuery(queryString, a);
        }
        catch (Exception expected)
        {
            if (IsQueryParserException(expected))
            {
                return;
            }
        }

        Fail("ParseException expected, not thrown");
    }

    public virtual void TestException()
    {
        AssertParseException("\"some phrase");
        AssertParseException("(foo bar");
        AssertParseException("foo bar))");
        AssertParseException("field:term:with:colon some more terms");
        AssertParseException("(sub query)^5.0^2.0 plus more");
        AssertParseException("secret AND illegal) AND access:confidential");
    }

    public virtual void TestBooleanQuery()
    {
        IndexSearcher.SetMaxClauseCount(2);
        Analyzer purWhitespaceAnalyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertParseException("one two three", purWhitespaceAnalyzer);
    }

    /// <summary>
    /// This test differs from TestPrecedenceQueryParser
    /// </summary>
    public virtual void TestPrecedence()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        Query query1 = GetQuery("A AND B OR C AND D", qp);
        Query query2 = GetQuery("+A +B +C +D", qp);
        AssertEquals(query1, query2);
    }

    public virtual void TestParsesBracketsIfQuoted()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("[\"a[i]\" TO \"b[i]\"]", a, "[a[i] TO b[i]]");
        AssertQueryEquals("{\"a[i]\" TO \"b[i]\"}", a, "{a[i] TO b[i]}");
        AssertQueryEquals("[\"a[i]\" TO \"b[i]\"}", a, "[a[i] TO b[i]}");
        AssertQueryEquals("{\"a[i]\" TO \"b[i]\"]", a, "{a[i] TO b[i]]");
        AssertQueryEquals("[\"a[i\\]\" TO \"b[i\\]\"]", a, "[a[i] TO b[i]]");
        AssertQueryEquals("[\"a\\[i\\]\" TO \"b\\[i\\]\"]", a, "[a[i] TO b[i]]");
        AssertQueryEquals("[\"a[i][j]\" TO \"b[i][j]\"]", a, "[a[i][j] TO b[i][j]]");
        AssertQueryEquals("[ \"2024-01-01T01:01:01+01:00[Europe/Warsaw]\" TO \"2025-01-01T01:01:01+01:00[Europe/Warsaw]\" ]", null, "[2024-01-01t01:01:01+01:00[europe/warsaw] TO 2025-01-01t01:01:01+01:00[europe/warsaw]]");
        // If the range terms aren't wrapped in quotes, a closing bracket will throw
        AssertParseException("[a[i] TO b[i]]");
        AssertParseException("[a\\[i\\] TO b\\[i\\]]");
    }

    public abstract void TestStarParsing();
    public virtual void TestEscapedWildcard()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        WildcardQuery q = new WildcardQuery(new Term("field", "foo\\?ba?r"));
        AssertEquals(q, GetQuery("foo\\?ba?r", qp));
    }

    public virtual void TestRegexps()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true));
        RegexpQuery q = new RegexpQuery(new Term("field", "[a-z][123]"));
        AssertEquals(q, GetQuery("/[a-z][123]/", qp));
        AssertEquals(q, GetQuery("/[A-Z][123]/", qp));
        AssertEquals(new BoostQuery(q, 0.5F), GetQuery("/[A-Z][123]/^0.5", qp));
        Query escaped = new RegexpQuery(new Term("field", "[a-z]\\/[123]"));
        AssertEquals(escaped, GetQuery("/[a-z]\\/[123]/", qp));
        Query escaped2 = new RegexpQuery(new Term("field", "[a-z]\\*[123]"));
        AssertEquals(escaped2, GetQuery("/[a-z]\\*[123]/", qp));
        BooleanQuery.Builder complex = new BooleanQuery.Builder();
        complex.Add(new RegexpQuery(new Term("field", "[a-z]\\/[123]")), Occur.MUST);
        complex.Add(new TermQuery(new Term("path", "/etc/init.d/")), Occur.MUST);
        complex.Add(new TermQuery(new Term("field", "/etc/init[.]d/lucene/")), Occur.SHOULD);
        AssertEquals(complex.Build(), GetQuery("/[a-z]\\/[123]/ AND path:\"/etc/init.d/\" OR \"/etc\\/init\\[.\\]d/lucene/\" ", qp));
        Query re = new RegexpQuery(new Term("field", "http.*"));
        AssertEquals(re, GetQuery("field:/http.*/", qp));
        AssertEquals(re, GetQuery("/http.*/", qp));
        re = new RegexpQuery(new Term("field", "http~0.5"));
        AssertEquals(re, GetQuery("field:/http~0.5/", qp));
        AssertEquals(re, GetQuery("/http~0.5/", qp));
        re = new RegexpQuery(new Term("field", "boo"));
        AssertEquals(re, GetQuery("field:/boo/", qp));
        AssertEquals(re, GetQuery("/boo/", qp));
        AssertEquals(new TermQuery(new Term("field", "/boo/")), GetQuery("\"/boo/\"", qp));
        AssertEquals(new TermQuery(new Term("field", "/boo/")), GetQuery("\\/boo\\/", qp));
        BooleanQuery.Builder two = new BooleanQuery.Builder();
        two.Add(new RegexpQuery(new Term("field", "foo")), Occur.SHOULD);
        two.Add(new RegexpQuery(new Term("field", "bar")), Occur.SHOULD);
        AssertEquals(two.Build(), GetQuery("field:/foo/ field:/bar/", qp));
        AssertEquals(two.Build(), GetQuery("/foo/ /bar/", qp));
        qp.SetMultiTermRewriteMethod(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        q = new RegexpQuery(new Term("field", "[a-z][123]"), RegExp.ALL, 0, ((_) => null), MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        AssertTrue(GetQuery("/[A-Z][123]/^0.5", qp) is BoostQuery);
        AssertTrue(((BoostQuery)(GetQuery("/[A-Z][123]/^0.5", qp))).GetQuery() is RegexpQuery);
        AssertEquals(MultiTermQuery.SCORING_BOOLEAN_REWRITE, ((RegexpQuery)(((BoostQuery)(GetQuery("/[A-Z][123]/^0.5", qp))).GetQuery())).GetRewriteMethod());
        AssertEquals(new BoostQuery(q, 0.5F), GetQuery("/[A-Z][123]/^0.5", qp));
    }

    public virtual void TestStopwords()
    {
        CharacterRunAutomaton stopSet = new CharacterRunAutomaton(new RegExp("the|foo").ToAutomaton());
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, stopSet));
        Query result = GetQuery("field:the OR field:foo", qp);
        AssertNotNull("result is null and it shouldn't be", result);
        AssertTrue("result is not a BooleanQuery", result is BooleanQuery || result is MatchNoDocsQuery);
        if (result is BooleanQuery)
        {
            AssertEquals(0, ((BooleanQuery)(result)).Clauses().Count);
        }

        result = GetQuery("field:woo OR field:the", qp);
        AssertNotNull("result is null and it shouldn't be", result);
        AssertTrue("result is not a TermQuery", result is TermQuery);
        result = GetQuery("(fieldX:xxxxx OR fieldy:xxxxxxxx)^2 AND (fieldx:the OR fieldy:foo)", qp);
        AssertNotNull("result is null and it shouldn't be", result);
        AssertTrue("result is not a BoostQuery", result is BoostQuery);
        result = ((BoostQuery)(result)).GetQuery();
        AssertTrue("result is not a BooleanQuery", result is BooleanQuery);
        if (VERBOSE)
            DummySystem.@out.Println("Result: " + result);
        AssertTrue(((BooleanQuery)(result)).Clauses().Count + " does not equal: " + 2, ((BooleanQuery)(result)).Clauses().Count == 2);
    }

    public virtual void TestPositionIncrement()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET));
        qp.SetEnablePositionIncrements(true);
        string qtxt = "\"the words in positions pos02578 are stopped in this phrasequery\"";
        //               0         2                      5           7  8
        int[] expectedPositions = new[]
        {
            1,
            3,
            4,
            6,
            9
        };
        PhraseQuery pq = (PhraseQuery)(GetQuery(qtxt, qp));
        // System.out.println("Query text: "+qtxt);
        // System.out.println("Result: "+pq);
        Term[] t = pq.GetTerms();
        int[] pos = pq.GetPositions();
        for (int i = 0; i < t.Length; i++)
        {
            // System.out.println(i+". "+t[i]+"  pos: "+pos[i]);
            AssertEquals("term " + i + " = " + t[i] + " has wrong term-position!", expectedPositions[i], pos[i]);
        }
    }

    public virtual void TestMatchAllDocs()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        AssertEquals(MatchAllDocsQuery.INSTANCE, GetQuery("*:*", qp));
        AssertEquals(MatchAllDocsQuery.INSTANCE, GetQuery("(*:*)", qp));
        BooleanQuery bq = (BooleanQuery)(GetQuery("+*:* -*:*", qp));
        AssertEquals(2, bq.Clauses().Count);
        foreach (BooleanClause clause in bq)
        {
            AssertTrue(clause.query is MatchAllDocsQuery);
        }
    }

    private void AssertHits(int expected, string query, IndexSearcher @is)
    {
        string oldDefaultField = GetDefaultField();
        SetDefaultField("date");
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        qp.SetLocale(System.Globalization.CultureInfo.GetCultureInfoByIetfLanguageTag("en"));
        Query q = GetQuery(query, qp);
        ScoreDoc[] hits = @is.Search(q, 1000).scoreDocs;
        AssertEquals(expected, hits.Length);
        SetDefaultField(oldDefaultField);
    }

    public override void Dispose()
    {
        qpAnalyzer = null;
        IndexSearcher.SetMaxClauseCount(originalMaxClauses);
        base.Dispose();
    }

    // LUCENE-2002: make sure defaults for StandardAnalyzer's
    // enableStopPositionIncr & QueryParser's enablePosIncr
    // "match"
    public virtual void TestPositionIncrements()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(a));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "the wizard of ozzy", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        Query q = GetQuery("\"wizard of ozzy\"", a);
        AssertEquals(1, s.Search(q, 1).totalHits.value);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// whitespace+lowercase analyzer with synonyms
    /// </summary>
    protected class Analyzer1 : Analyzer
    {
        public Analyzer1() : base()
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new MockSynonymFilter(tokenizer));
        }
    }

    /// <summary>
    /// whitespace+lowercase analyzer without synonyms
    /// </summary>
    protected class Analyzer2 : Analyzer
    {
        public Analyzer2() : base()
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, true));
        }
    }

    public abstract void TestNewFieldQuery();
    /// <summary>
    /// Mock collation analyzer: indexes terms as "collated" + term
    /// </summary>
    private class MockCollationFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt;
        public MockCollationFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                string term = termAtt.ToString();
                termAtt.SetEmpty().Append("collated").Append(term);
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    private class MockCollationAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new MockCollationFilter(tokenizer));
        }

        public override TokenStream Normalize(string fieldName, TokenStream @in)
        {
            return new MockCollationFilter(new LowerCaseFilter(@in));
        }
    }

    public virtual void TestCollatedRange()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockCollationAnalyzer());
        Query expected = TermRangeQuery.NewStringRange(GetDefaultField(), "collatedabc", "collateddef", true, true);
        Query actual = GetQuery("[abc TO def]", qp);
        AssertEquals(expected, actual);
    }

    public virtual void TestDistanceAsEditsParsing()
    {
        FuzzyQuery q = (FuzzyQuery)(GetQuery("foobar~2", new MockAnalyzer(Random())));
        AssertEquals(2, q.GetMaxEdits());
    }

    public virtual void TestPhraseQueryToString()
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET);
        CommonQueryParserConfiguration qp = GetParserConfig(analyzer);
        qp.SetEnablePositionIncrements(true);
        PhraseQuery q = (PhraseQuery)(GetQuery("\"this hi this is a test is\"", qp));
        AssertEquals("field:\"? hi ? ? ? test\"", q.ToString());
    }

    public virtual void TestParseWildcardAndPhraseQueries()
    {
        string field = "content";
        string oldDefaultField = GetDefaultField();
        SetDefaultField(field);
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random()));
        qp.SetAllowLeadingWildcard(true);
        string[][] prefixQueries = new[]
        {
            new[]
            {
                "a*",
                "ab*",
                "abc*"
            },
            new[]
            {
                "h*",
                "hi*",
                "hij*",
                "\\\\7*"
            },
            new[]
            {
                "o*",
                "op*",
                "opq*",
                "\\\\\\\\*"
            }
        };
        string[][] wildcardQueries = new[]
        {
            new[]
            {
                "*a*",
                "*ab*",
                "*abc**",
                "ab*e*",
                "*g?",
                "*f?1",
                "abc**"
            },
            new[]
            {
                "*h*",
                "*hi*",
                "*hij**",
                "hi*k*",
                "*n?",
                "*m?1",
                "hij**"
            },
            new[]
            {
                "*o*",
                "*op*",
                "*opq**",
                "op*q*",
                "*u?",
                "*t?1",
                "opq**"
            }
        };
        // test queries that must be prefix queries
        for (int i = 0; i < prefixQueries.Length; i++)
        {
            for (int j = 0; j < prefixQueries[i].Length; j++)
            {
                string queryString = prefixQueries[i][j];
                Query q = GetQuery(queryString, qp);
                AssertEquals(typeof(PrefixQuery), q.GetType());
            }
        }

        // test queries that must be wildcard queries
        for (int i = 0; i < wildcardQueries.Length; i++)
        {
            for (int j = 0; j < wildcardQueries[i].Length; j++)
            {
                string qtxt = wildcardQueries[i][j];
                Query q = GetQuery(qtxt, qp);
                AssertEquals(typeof(WildcardQuery), q.GetType());
            }
        }

        SetDefaultField(oldDefaultField);
    }

    public virtual void TestPhraseQueryPositionIncrements()
    {
        CharacterRunAutomaton stopStopList = new CharacterRunAutomaton(new RegExp("[sS][tT][oO][pP]").ToAutomaton());
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false, stopStopList));
        qp.SetEnablePositionIncrements(true);
        PhraseQuery.Builder phraseQuery = new PhraseQuery.Builder();
        phraseQuery.Add(new Term("field", "1"));
        phraseQuery.Add(new Term("field", "2"), 2);
        AssertEquals(phraseQuery.Build(), GetQuery("\"1 stop 2\"", qp));
    }

    public virtual void TestMatchAllQueryParsing()
    {
        // test simple parsing of MatchAllDocsQuery
        string oldDefaultField = GetDefaultField();
        SetDefaultField("key");
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random()));
        AssertEquals(MatchAllDocsQuery.INSTANCE, GetQuery(MatchAllDocsQuery.INSTANCE.ToString(), qp));
        // test parsing with non-default boost
        Query query = MatchAllDocsQuery.INSTANCE;
        query = new BoostQuery(query, 2.3F);
        AssertEquals(query, GetQuery(query.ToString(), qp));
        SetDefaultField(oldDefaultField);
    }

    public virtual void TestNestedAndClausesFoo()
    {
        string query = "(field1:[1 TO *] AND field1:[* TO 2]) AND field2:(z)";
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(TermRangeQuery.NewStringRange("field1", "1", null, true, true), BooleanClause.Occur.MUST);
        bq.Add(TermRangeQuery.NewStringRange("field1", null, "2", true, true), BooleanClause.Occur.MUST);
        q.Add(bq.Build(), BooleanClause.Occur.MUST);
        q.Add(new TermQuery(new Term("field2", "z")), BooleanClause.Occur.MUST);
        AssertEquals(q.Build(), GetQuery(query, new MockAnalyzer(Random())));
    }
}