using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queryparser.Charstream;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Parser;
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

namespace Lucene.Queryparser.Flexible.Standard;
public class TestQPHelper : LuceneTestCase
{
    public static Analyzer qpAnalyzer;
    [BeforeClass]
    public static void BeforeClass()
    {
        qpAnalyzer = new QPTestAnalyzer();
    }

    [AfterClass]
    public static void AfterClass()
    {
        qpAnalyzer = null;
    }

    public sealed class QPTestFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
        /// <summary>
        /// Filter which discards the token 'stop' and which expands the token 'phrase' into 'phrase1
        /// phrase2'
        /// </summary>
        public QPTestFilter(TokenStream @in) : base(@in)
        {
        }

        private bool inPhrase = false;
        private int savedStart = 0;
        private int savedEnd = 0;
        public override bool IncrementToken()
        {
            if (inPhrase)
            {
                inPhrase = false;
                ClearAttributes();
                termAtt.SetEmpty().Append("phrase2");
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

        public override void Reset()
        {
            base.Reset();
            this.inPhrase = false;
            this.savedStart = 0;
            this.savedEnd = 0;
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

    public class QPTestParser : StandardQueryParser
    {
        public QPTestParser(Analyzer a)
        {
            ((QueryNodeProcessorPipeline)(GetQueryNodeProcessor())).Add(new QPTestParserQueryNodeProcessor());
            this.SetAnalyzer(a);
        }

        private class QPTestParserQueryNodeProcessor : QueryNodeProcessorImpl
        {
            protected override QueryNode PostProcessNode(QueryNode node)
            {
                return node;
            }

            protected override QueryNode PreProcessNode(QueryNode node)
            {
                if (node is WildcardQueryNode || node is FuzzyQueryNode)
                {
                    throw new QueryNodeException(new MessageImpl(QueryParserMessages.EMPTY_MESSAGE));
                }

                return node;
            }

            protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
            {
                return children;
            }
        }
    }

    private int originalMaxClauses;
    public override void SetUp()
    {
        base.SetUp();
        originalMaxClauses = IndexSearcher.GetMaxClauseCount();
    }

    public virtual StandardQueryParser GetParser(Analyzer a)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(a);
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.OR);
        return qp;
    }

    public virtual Query GetQuery(string query, Analyzer a)
    {
        return GetParser(a).Parse(query, "field");
    }

    public virtual Query GetQueryAllowLeadingWildcard(string query, Analyzer a)
    {
        StandardQueryParser parser = GetParser(a);
        parser.SetAllowLeadingWildcard(true);
        return parser.Parse(query, "field");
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

    public virtual void AssertQueryEqualsAllowLeadingWildcard(string query, Analyzer a, string result)
    {
        Query q = GetQueryAllowLeadingWildcard(query, a);
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertQueryEquals(StandardQueryParser qp, string field, string query, string result)
    {
        Query q = qp.Parse(query, field);
        string s = q.ToString(field);
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertEscapedQueryEquals(string query, Analyzer a, string result)
    {
        string escapedQuery = QueryParserUtil.Escape(query);
        if (!escapedQuery.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + escapedQuery + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertWildcardQueryEquals(string query, string result, bool allowLeadingWildcard)
    {
        StandardQueryParser qp = GetParser(null);
        qp.SetAllowLeadingWildcard(allowLeadingWildcard);
        Query q = qp.Parse(query, "field");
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
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(a);
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        return qp.Parse(query, "field");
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

    public virtual void TestConstantScoreAutoRewrite()
    {
        StandardQueryParser qp = new StandardQueryParser(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        Query q = qp.Parse("foo*bar", "field");
        AssertTrue(q is WildcardQuery);
        AssertEquals(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, ((MultiTermQuery)(q)).GetRewriteMethod());
        q = qp.Parse("foo*", "field");
        AssertTrue(q is PrefixQuery);
        AssertEquals(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, ((MultiTermQuery)(q)).GetRewriteMethod());
        q = qp.Parse("[a TO z]", "field");
        AssertTrue(q is TermRangeQuery);
        AssertEquals(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, ((MultiTermQuery)(q)).GetRewriteMethod());
    }

    public virtual void TestCJK()
    {
        // Test Ideographic Space - As wide as a CJK character cell (fullwidth)
        // used google to translate the word "term" to japanese -> ??
        AssertQueryEquals("term　term　term", null, "term term term");
        AssertQueryEqualsAllowLeadingWildcard("??　??　??", null, "?? ?? ??");
    }

    // individual CJK chars as terms, like StandardAnalyzer
    private class SimpleCJKTokenizer : Tokenizer
    {
        private CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        public SimpleCJKTokenizer() : base()
        {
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
        expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        inner.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.SHOULD);
        inner.Add(new TermQuery(new Term("field", "国")), BooleanClause.Occur.SHOULD);
        expected.Add(inner.Build(), BooleanClause.Occur.MUST);
        AssertEquals(expected.Build(), GetQuery("中 AND 中国", new SimpleCJKAnalyzer()));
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

    public virtual void TestSimple()
    {
        AssertQueryEquals("field=a", null, "a");
        AssertQueryEquals("\"term germ\"~2", null, "\"term germ\"~2");
        AssertQueryEquals("term term term", null, "term term term");
        AssertQueryEquals("türm term term", new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false), "türm term term");
        AssertQueryEquals("ümlaut", new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false), "ümlaut");
        AssertQueryEquals("a AND b", null, "+a +b");
        AssertQueryEquals("(a AND b)", null, "+a +b");
        AssertQueryEquals("c OR (a AND b)", null, "c (+a +b)");
        AssertQueryEquals("a AND NOT b", null, "+a -b");
        AssertQueryEquals("a AND -b", null, "+a -b");
        AssertQueryEquals("a AND !b", null, "+a -b");
        AssertQueryEquals("a && b", null, "+a +b");
        AssertQueryEquals("a && ! b", null, "+a -b");
        AssertQueryEquals("a OR b", null, "a b");
        AssertQueryEquals("a || b", null, "a b");
        AssertQueryEquals("a OR !b", null, "a -b");
        AssertQueryEquals("a OR ! b", null, "a -b");
        AssertQueryEquals("a OR -b", null, "a -b");
        AssertQueryEquals("+term -term term", null, "+term -term term");
        AssertQueryEquals("foo:term AND field:anotherTerm", null, "+foo:term +anotherterm");
        AssertQueryEquals("term AND \"phrase phrase\"", null, "+term +\"phrase phrase\"");
        AssertQueryEquals("\"hello there\"", null, "\"hello there\"");
        AssertTrue(GetQuery("a AND b", null) is BooleanQuery);
        AssertTrue(GetQuery("hello", null) is TermQuery);
        AssertTrue(GetQuery("\"hello there\"", null) is PhraseQuery);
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

    public virtual void TestParse()
    {
        StandardSyntaxParser p = new StandardSyntaxParser(new FastCharStream(new System.IO.StringReader("")));
        p.ReInit(new FastCharStream(new System.IO.StringReader("title:(dog OR cat)")));
        System.@out.Println(p.TopLevelQuery("_fld_"));
    }

    public virtual void TestPunct()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("a&b", a, "a&b");
        AssertQueryEquals("a&&b", a, "a&&b");
        AssertQueryEquals(".NET", a, ".NET");
    }

    public virtual void TestGroup()
    {
        AssertQueryEquals("!(a AND b) OR c", null, "-(+a +b) c");
        AssertQueryEquals("!(a AND b) AND c", null, "-(+a +b) +c");
        AssertQueryEquals("((a AND b) AND c)", null, "+(+a +b) +c");
        AssertQueryEquals("(a AND b) AND c", null, "+(+a +b) +c");
        AssertQueryEquals("b !(a AND b)", null, "b -(+a +b)");
        AssertQueryEquals("(a AND b)^4 OR c", null, "(+a +b)^4.0 c");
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
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("3", a, "3");
        AssertQueryEquals("term 1.0 1 2", a, "term 1.0 1 2");
        AssertQueryEquals("term term1 term2", a, "term term1 term2");
    }

    public virtual void TestLeadingNegation()
    {
        AssertQueryEquals("-term", null, "-term");
        AssertQueryEquals("!term", null, "-term");
        AssertQueryEquals("NOT term", null, "-term");
    }

    public virtual void TestNegationInParentheses()
    {
        AssertQueryEquals("(-a)", null, "-a");
        AssertQueryEquals("(!a)", null, "-a");
        AssertQueryEquals("(NOT a)", null, "-a");
        AssertQueryEquals("a (!b)", null, "a (-b)");
        AssertQueryEquals("+a +(!b)", null, "+a +(-b)");
        AssertQueryEquals("a AND (!b)", null, "+a +(-b)");
        AssertQueryEquals("a (NOT b)", null, "a (-b)");
        AssertQueryEquals("a AND (NOT b)", null, "+a +(-b)");
    }

    public virtual void TestWildcard()
    {
        AssertQueryEquals("term*", null, "term*");
        AssertQueryEquals("term*^2", null, "(term*)^2.0");
        AssertQueryEquals("term~", null, "term~2");
        AssertQueryEquals("term~0.7", null, "term~1");
        AssertQueryEquals("term~^3", null, "(term~2)^3.0");
        AssertQueryEquals("term*germ", null, "term*germ");
        AssertQueryEquals("term*germ^3", null, "(term*germ)^3.0");
        AssertTrue(GetQuery("term*", null) is PrefixQuery);
        AssertTrue(GetQuery("term*^2", null) is BoostQuery);
        AssertTrue(((BoostQuery)(GetQuery("term*^2", null))).GetQuery() is PrefixQuery);
        AssertTrue(GetQuery("term~", null) is FuzzyQuery);
        AssertTrue(GetQuery("term~0.7", null) is FuzzyQuery);
        FuzzyQuery fq = (FuzzyQuery)(GetQuery("term~0.7", null));
        AssertEquals(1, fq.GetMaxEdits());
        AssertEquals(FuzzyQuery.defaultPrefixLength, fq.GetPrefixLength());
        fq = (FuzzyQuery)(GetQuery("term~", null));
        AssertEquals(2, fq.GetMaxEdits());
        AssertEquals(FuzzyQuery.defaultPrefixLength, fq.GetPrefixLength());
        // value > 1, throws exception
        AssertQueryNodeException("term~1.1");
        // Boost must be applied to FuzzyOp.
        AssertQueryNodeException("term^3~");
        AssertTrue(GetQuery("term*germ", null) is WildcardQuery);
        /*
         * Tests to see that wild card terms are (or are not) properly lower-cased
         * with propery parser configuration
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
        // Fuzzy queries:
        AssertWildcardQueryEquals("Term~", "term~2");
        // Range queries:
        // TODO: implement this on QueryParser
        // Q0002E_INVALID_SYNTAX_CANNOT_PARSE: Syntax Error, cannot parse '[A TO
        // C]': Lexical error at line 1, column 1. Encountered: "[" (91), after
        // : ""
        AssertWildcardQueryEquals("[A TO C]", "[a TO c]");
        // Test suffix queries: first disallow
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            AssertWildcardQueryEquals("*Term", "*term");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            AssertWildcardQueryEquals("?Term", "?term");
        }));
        // Test suffix queries: then allow
        AssertWildcardQueryEquals("*Term", "*term", true);
        AssertWildcardQueryEquals("?Term", "?term", true);
    }

    public virtual void TestLeadingWildcardType()
    {
        StandardQueryParser qp = GetParser(null);
        qp.SetAllowLeadingWildcard(true);
        AssertEquals(typeof(WildcardQuery), qp.Parse("t*erm*", "field").GetType());
        AssertEquals(typeof(WildcardQuery), qp.Parse("?term*", "field").GetType());
        AssertEquals(typeof(WildcardQuery), qp.Parse("*term*", "field").GetType());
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
        AssertQueryEquals("term phrase term", qpAnalyzer, "term (phrase1 phrase2) term");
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
    }

    public virtual void TestRange()
    {
        AssertQueryEquals("[ a TO z]", null, "[a TO z]");
        AssertEquals(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, ((TermRangeQuery)(GetQuery("[ a TO z]", null))).GetRewriteMethod());
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetMultiTermRewriteMethod(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        AssertEquals(MultiTermQuery.SCORING_BOOLEAN_REWRITE, ((TermRangeQuery)(qp.Parse("[ a TO z]", "field"))).GetRewriteMethod());
        // test open ranges
        AssertQueryEquals("[ a TO * ]", null, "[a TO *]");
        AssertQueryEquals("[ * TO z ]", null, "[* TO z]");
        AssertQueryEquals("[ * TO * ]", null, "[* TO *]");
        AssertQueryEquals("field>=a", null, "[a TO *]");
        AssertQueryEquals("field>a", null, "{a TO *]");
        AssertQueryEquals("field<=a", null, "[* TO a]");
        AssertQueryEquals("field<a", null, "[* TO a}");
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
        AssertQueryEquals("( bar blar { a TO z}) ", null, "bar blar {a TO z}");
        AssertQueryEquals("gack ( bar blar { a TO z}) ", null, "gack (bar blar {a TO z})");
    }

    /// <summary>
    /// for testing DateTools support
    /// </summary>
    private string GetDate(string s, DateTools.Resolution resolution)
    {
        // we use the default Locale since LuceneTestCase randomizes it
        DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, Locale.GetDefault());
        return GetDate(df.Parse(s), resolution);
    }

    /// <summary>
    /// for testing DateTools support
    /// </summary>
    private string GetDate(Date d, DateTools.Resolution resolution)
    {
        return DateTools.DateToString(d, resolution);
    }

    private string EscapeDateString(string s)
    {
        if (s.Contains(" "))
        {
            return "\"" + s + "\"";
        }
        else
        {
            return s;
        }
    }

    private string GetLocalizedDate(int year, int month, int day)
    {
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, Locale.GetDefault());
        Calendar calendar = new GregorianCalendar(TimeZone.GetDefault(), Locale.GetDefault());
        calendar.Clear();
        calendar.Set(year, month, day);
        calendar[Calendar.HOUR_OF_DAY] = 23;
        calendar[Calendar.MINUTE] = 59;
        calendar[Calendar.SECOND] = 59;
        calendar[Calendar.MILLISECOND] = 999;
        return df.Format(calendar.GetTime());
    }

    public virtual void TestDateRange()
    {
        string startDate = GetLocalizedDate(2002, 1, 1);
        string endDate = GetLocalizedDate(2002, 1, 4);
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        Calendar endDateExpected = new GregorianCalendar(TimeZone.GetDefault(), Locale.GetDefault());
        endDateExpected.Clear();
        endDateExpected.Set(2002, 1, 4, 23, 59, 59);
        endDateExpected[Calendar.MILLISECOND] = 999;
        string defaultField = "default";
        string monthField = "month";
        string hourField = "hour";
        StandardQueryParser qp = new StandardQueryParser();
        Dictionary<CharSequence, DateTools.Resolution> dateRes = new Dictionary();
        // set a field specific date resolution
        dateRes.Put(monthField, DateTools.Resolution.MONTH);
        qp.SetDateResolutionMap(dateRes);
        // set default date resolution to MILLISECOND
        qp.SetDateResolution(DateTools.Resolution.MILLISECOND);
        // set second field specific date resolution
        dateRes.Put(hourField, DateTools.Resolution.HOUR);
        qp.SetDateResolutionMap(dateRes);
        // for this field no field specific date resolution has been set,
        // so verify if the default resolution is used
        AssertDateRangeQueryEquals(qp, defaultField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.MILLISECOND);
        // verify if field specific date resolutions are used for these two
        // fields
        AssertDateRangeQueryEquals(qp, monthField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.MONTH);
        AssertDateRangeQueryEquals(qp, hourField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.HOUR);
    }

    public virtual void AssertDateRangeQueryEquals(StandardQueryParser qp, string field, string startDate, string endDate, Date endDateInclusive, DateTools.Resolution resolution)
    {
        AssertQueryEquals(qp, field, field + ":[" + EscapeDateString(startDate) + " TO " + EscapeDateString(endDate) + "]", "[" + GetDate(startDate, resolution) + " TO " + GetDate(endDateInclusive, resolution) + "]");
        AssertQueryEquals(qp, field, field + ":{" + EscapeDateString(startDate) + " TO " + EscapeDateString(endDate) + "}", "{" + GetDate(startDate, resolution) + " TO " + GetDate(endDate, resolution) + "}");
    }

    public virtual void TestEscaped()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("\\*", a, "*");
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
        AssertQueryEquals("a:b\\-?c", a, "a:b-?c");
        AssertQueryEquals("a:b\\+?c", a, "a:b+?c");
        AssertQueryEquals("a:b\\:?c", a, "a:b:?c");
        AssertQueryEquals("a:b\\\\?c", a, "a:b\\?c");
        AssertQueryEquals("a:b\\-c~", a, "a:b-c~2");
        AssertQueryEquals("a:b\\+c~", a, "a:b+c~2");
        AssertQueryEquals("a:b\\:c~", a, "a:b:c~2");
        AssertQueryEquals("a:b\\\\c~", a, "a:b\\c~2");
        // TODO: implement Range queries on QueryParser
        AssertQueryEquals("[ a\\- TO a\\+ ]", null, "[a- TO a+]");
        AssertQueryEquals("[ a\\: TO a\\~ ]", null, "[a: TO a~]");
        AssertQueryEquals("[ a\\\\ TO a\\* ]", null, "[a\\ TO a*]");
        AssertQueryEquals("[\"c\\:\\\\temp\\\\\\~foo0.txt\" TO \"c\\:\\\\temp\\\\\\~foo9.txt\"]", a, "[c:\\temp\\~foo0.txt TO c:\\temp\\~foo9.txt]");
        AssertQueryEquals("a\\\\\\+b", a, "a\\+b");
        AssertQueryEquals("a \\\"b c\\\" d", a, "a \"b c\" d");
        AssertQueryEquals("\"a \\\"b c\\\" d\"", a, "\"a \"b c\" d\"");
        AssertQueryEquals("\"a \\+b c d\"", a, "\"a +b c d\"");
        AssertQueryEquals("c\\:\\\\temp\\\\\\~foo.txt", a, "c:\\temp\\~foo.txt");
        // there must be a character after the
        AssertQueryNodeException("XY\\");
        // escape char
        // test unicode escaping
        AssertQueryEquals("a\\u0062c", a, "abc");
        AssertQueryEquals("XY\\u005a", a, "XYZ");
        AssertQueryEquals("XY\\u005A", a, "XYZ");
        AssertQueryEquals("\"a \\\\\\u0028\\u0062\\\" c\"", a, "\"a \\(b\" c\"");
        // test non-hex character in escaped
        AssertQueryNodeException("XY\\u005G");
        // unicode sequence
        // test incomplete escaped unicode
        AssertQueryNodeException("XY\\u005");
        // sequence
        // Tests bug LUCENE-800
        AssertQueryEquals("(item:\\\\ item:ABCD\\\\)", a, "item:\\ item:ABCD\\");
        // unmatched closing
        AssertQueryNodeException("(item:\\\\ item:ABCD\\\\))");
        // paranthesis
        AssertQueryEquals("\\*", a, "*");
        // escaped backslash
        AssertQueryEquals("\\\\", a, "\\");
        // a backslash must always be escaped
        AssertQueryNodeException("\\");
        // LUCENE-1189
        AssertQueryEquals("(\"a\\\\\") or (\"b\")", a, "a\\ or b");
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

    [SkippableFact("flexible queryparser shouldn't escape wildcard terms")]
    public virtual void TestEscapedWildcard()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        WildcardQuery q = new WildcardQuery(new Term("field", "foo\\?ba?r"));
        AssertEquals(q, qp.Parse("foo\\?ba?r", "field"));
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
        AssertQueryEqualsDOA("term term +term", null, "+term +term +term");
        AssertQueryEqualsDOA("term +term +term", null, "+term +term +term");
        AssertQueryEqualsDOA("-term term term", null, "-term +term +term");
    }

    public virtual void TestBoost()
    {
        CharacterRunAutomaton stopSet = new CharacterRunAutomaton(Automata.MakeString("on"));
        Analyzer oneStopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, stopSet);
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(oneStopAnalyzer);
        Query q = qp.Parse("on^1.0", "field");
        AssertNotNull(q);
        q = qp.Parse("\"hello\"^2.0", "field");
        AssertNotNull(q);
        AssertEquals(((BoostQuery)(q)).GetBoost(), (float)(2.0), (float)(0.5));
        q = qp.Parse("hello^2.0", "field");
        AssertNotNull(q);
        AssertEquals(((BoostQuery)(q)).GetBoost(), (float)(2.0), (float)(0.5));
        q = qp.Parse("\"on\"^1.0", "field");
        AssertNotNull(q);
        StandardQueryParser qp2 = new StandardQueryParser();
        qp2.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET));
        q = qp2.Parse("the^3", "field");
        // "the" is a stop word so the result is an empty query:
        AssertNotNull(q);
        AssertMatchNoDocsQuery(q);
        AssertFalse(q is BoostQuery);
    }

    public virtual void AssertQueryNodeException(string queryString)
    {
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            GetQuery(queryString, null);
        }));
    }

    public virtual void TestException()
    {
        // disallowed by default
        AssertQueryNodeException("*leadingWildcard");
        AssertQueryNodeException("\"some phrase");
        AssertQueryNodeException("(foo bar");
        AssertQueryNodeException("foo bar))");
        AssertQueryNodeException("field:term:with:colon some more terms");
        AssertQueryNodeException("(sub query)^5.0^2.0 plus more");
        AssertQueryNodeException("secret AND illegal) AND access:confidential");
    }

    // Wildcard queries should not be allowed
    public virtual void TestCustomQueryParserWildcard()
    {
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            new QPTestParser(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).Parse("a?t", "contents");
        }));
    }

    // Fuzzy queries should not be allowed"
    public virtual void TestCustomQueryParserFuzzy()
    {
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            new QPTestParser(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).Parse("xunit~", "contents");
        }));
    }

    // too many boolean clauses, so ParseException is expected
    public virtual void TestBooleanQuery()
    {
        IndexSearcher.SetMaxClauseCount(2);
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            StandardQueryParser qp = new StandardQueryParser();
            qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
            qp.Parse("one two three", "field");
        }));
    }

    /// <summary>
    /// This test differs from TestPrecedenceQueryParser
    /// </summary>
    public virtual void TestPrecedence()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        Query query1 = qp.Parse("A AND B OR C AND D", "field");
        Query query2 = qp.Parse("+A +B +C +D", "field");
        AssertEquals(query1, query2);
    }

    public virtual void TestStarParsing()
    {
    }

    public virtual void TestRegexps()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true));
        string df = "field";
        RegexpQuery q = new RegexpQuery(new Term("field", "[a-z][123]"));
        AssertEquals(q, qp.Parse("/[a-z][123]/", df));
        AssertEquals(q, qp.Parse("/[A-Z][123]/", df));
        AssertEquals(new BoostQuery(q, 0.5F), qp.Parse("/[A-Z][123]/^0.5", df));
        Query escaped = new RegexpQuery(new Term("field", "[a-z]\\/[123]"));
        AssertEquals(escaped, qp.Parse("/[a-z]\\/[123]/", df));
        Query escaped2 = new RegexpQuery(new Term("field", "[a-z]\\*[123]"));
        AssertEquals(escaped2, qp.Parse("/[a-z]\\*[123]/", df));
        BooleanQuery.Builder complex = new BooleanQuery.Builder();
        complex.Add(new RegexpQuery(new Term("field", "[a-z]\\/[123]")), Occur.MUST);
        complex.Add(new TermQuery(new Term("path", "/etc/init.d/")), Occur.MUST);
        complex.Add(new TermQuery(new Term("field", "/etc/init[.]d/lucene/")), Occur.SHOULD);
        AssertEquals(complex.Build(), qp.Parse("/[a-z]\\/[123]/ AND path:\"/etc/init.d/\" OR \"/etc\\/init\\[.\\]d/lucene/\" ", df));
        Query re = new RegexpQuery(new Term("field", "http.*"));
        AssertEquals(re, qp.Parse("field:/http.*/", df));
        AssertEquals(re, qp.Parse("/http.*/", df));
        re = new RegexpQuery(new Term("field", "http~0.5"));
        AssertEquals(re, qp.Parse("field:/http~0.5/", df));
        AssertEquals(re, qp.Parse("/http~0.5/", df));
        // fuzzy op doesn't apply to regexps.
        AssertQueryNodeException("/http/~2");
        re = new RegexpQuery(new Term("field", "boo"));
        AssertEquals(re, qp.Parse("field:/boo/", df));
        AssertEquals(re, qp.Parse("/boo/", df));
        AssertEquals(new TermQuery(new Term("field", "/boo/")), qp.Parse("\"/boo/\"", df));
        AssertEquals(new TermQuery(new Term("field", "/boo/")), qp.Parse("\\/boo\\/", df));
        BooleanQuery.Builder two = new BooleanQuery.Builder();
        two.Add(new RegexpQuery(new Term("field", "foo")), Occur.SHOULD);
        two.Add(new RegexpQuery(new Term("field", "bar")), Occur.SHOULD);
        AssertEquals(two.Build(), qp.Parse("field:/foo/ field:/bar/", df));
        AssertEquals(two.Build(), qp.Parse("/foo/ /bar/", df));
        qp.SetMultiTermRewriteMethod(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        q = new RegexpQuery(new Term("field", "[a-z][123]"), RegExp.ALL, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        AssertEquals(new BoostQuery(q, 0.5F), qp.Parse("/[A-Z][123]/^0.5", df));
        AssertEquals(MultiTermQuery.SCORING_BOOLEAN_REWRITE, ((RegexpQuery)((((BoostQuery)(qp.Parse("/[A-Z][123]/^0.5", df))).GetQuery()))).GetRewriteMethod());
    }

    public virtual void TestStopwords()
    {
        StandardQueryParser qp = new StandardQueryParser();
        CharacterRunAutomaton stopSet = new CharacterRunAutomaton(new RegExp("the|foo").ToAutomaton());
        qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, stopSet));
        Query result = qp.Parse("a:the OR a:foo", "a");
        AssertNotNull("result is null and it shouldn't be", result);
        AssertTrue("result is not a MatchNoDocsQuery", result is MatchNoDocsQuery);
        result = qp.Parse("a:woo OR a:the", "a");
        AssertNotNull("result is null and it shouldn't be", result);
        AssertTrue("result is not a TermQuery", result is TermQuery);
        result = qp.Parse("(fieldX:xxxxx OR fieldy:xxxxxxxx)^2 AND (fieldx:the OR fieldy:foo)", "a");
        Query expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("fieldX", "xxxxx")), Occur.SHOULD).Add(new TermQuery(new Term("fieldy", "xxxxxxxx")), Occur.SHOULD).Build();
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, result);
    }

    public virtual void TestPositionIncrement()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET));
        qp.SetEnablePositionIncrements(true);
        string qtxt = "\"the words in poisitions pos02578 are stopped in this phrasequery\"";
        // 0 2 5 7 8
        int[] expectedPositions = new[]
        {
            1,
            3,
            4,
            6,
            9
        };
        PhraseQuery pq = (PhraseQuery)(qp.Parse(qtxt, "a"));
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
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        AssertEquals(new MatchAllDocsQuery(), qp.Parse("*:*", "field"));
        AssertEquals(new MatchAllDocsQuery(), qp.Parse("(*:*)", "field"));
        BooleanQuery bq = (BooleanQuery)(qp.Parse("+*:* -*:*", "field"));
        foreach (BooleanClause c in bq)
        {
            AssertTrue(c.Query().GetType() == typeof(MatchAllDocsQuery));
        }
    }

    public override void TearDown()
    {
        IndexSearcher.SetMaxClauseCount(originalMaxClauses);
        base.TearDown();
    }

    private class CannedTokenizer : Tokenizer
    {
        private int upto = 0;
        private readonly PositionIncrementAttribute posIncr = AddAttribute(typeof(PositionIncrementAttribute));
        private readonly CharTermAttribute term = AddAttribute(typeof(CharTermAttribute));
        public CannedTokenizer() : base()
        {
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            if (upto == 4)
            {
                return false;
            }

            if (upto == 0)
            {
                posIncr.SetPositionIncrement(1);
                term.SetEmpty().Append("a");
            }
            else if (upto == 1)
            {
                posIncr.SetPositionIncrement(1);
                term.SetEmpty().Append("b");
            }
            else if (upto == 2)
            {
                posIncr.SetPositionIncrement(0);
                term.SetEmpty().Append("c");
            }
            else
            {
                posIncr.SetPositionIncrement(0);
                term.SetEmpty().Append("d");
            }

            upto++;
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            this.upto = 0;
        }
    }

    private class CannedAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string ignored)
        {
            return new TokenStreamComponents(new CannedTokenizer());
        }
    }

    public virtual void TestMultiPhraseQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new CannedAnalyzer()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r);
        Query q = new StandardQueryParser(new CannedAnalyzer()).Parse("\"a\"", "field");
        AssertTrue(q is MultiPhraseQuery);
        AssertEquals(1, s.Search(q, 10).totalHits.Value());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRegexQueryParsing()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        StandardQueryParser parser = new StandardQueryParser();
        parser.SetMultiFields(fields);
        parser.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        parser.SetAnalyzer(new MockAnalyzer(Random()));
        BooleanQuery.Builder exp = new BooleanQuery.Builder();
        exp.Add(new BooleanClause(new RegexpQuery(new Term("b", "ab.+")), BooleanClause.Occur.SHOULD)); // TODO spezification? was "MUST"
        exp.Add(new BooleanClause(new RegexpQuery(new Term("t", "ab.+")), BooleanClause.Occur.SHOULD)); // TODO spezification? was "MUST"
        AssertEquals(exp.Build(), parser.Parse("/ab.+/", null));
        RegexpQuery regexpQueryexp = new RegexpQuery(new Term("test", "[abc]?[0-9]"));
        AssertEquals(regexpQueryexp, parser.Parse("test:/[abc]?[0-9]/", null));
    }
}